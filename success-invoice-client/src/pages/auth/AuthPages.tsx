import React, { useEffect, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { FileText, CheckCircle2, MailCheck, ArrowLeft } from "lucide-react";
import { authApi } from "../../api/endpoints";
import { ApiClientError } from "../../api/client";
import { useAuth } from "../../contexts/AuthContext";
import { useToast } from "../../contexts/ToastContext";
import { Button, Input, Select } from "../../components/ui/Primitives";

const DEFAULT_JOB_OPTIONS = [
	"Business Owner / Founder",
	"Finance & Accounting",
	"Operations Manager",
	"Sales & Marketing",
	"Freelancer / Consultant",
	"Project Manager",
	"Administrator",
	"IT / Software Engineer",
	"Procurement / Supply Chain",
	"Other",
];

const AuthCardLayout: React.FC<{ title: string; subtitle: string; children: React.ReactNode }> = ({ title, subtitle, children }) => (
	<div className="min-h-screen flex items-center justify-center bg-gradient-to-br from-[#EEF6FF] via-[#DBEAFE] to-[#BFDBFE]/60 px-4 py-10">
		<div className="w-full max-w-md bg-white rounded-3xl border border-[#BFDBFE] shadow-xl p-7 sm:p-8">
			<div className="flex items-center gap-3 mb-6">
				<div className="h-11 w-11 rounded-2xl bg-gradient-to-br from-[#93C5FD] via-[#3B82F6] to-[#1D4ED8] flex items-center justify-center text-white shadow-md">
					<FileText className="h-6 w-6" />
				</div>
				<div>
					<h1 className="text-xl font-extrabold text-[#172554] leading-tight">{title}</h1>
					<p className="text-xs text-slate-500 mt-0.5">{subtitle}</p>
				</div>
			</div>
			{children}
		</div>
	</div>
);

export const LoginPage: React.FC = () => {
	const { login, isAuthenticated } = useAuth();
	const { toast } = useToast();
	const navigate = useNavigate();

	const [email, setEmail] = useState("");
	const [password, setPassword] = useState("");
	const [error, setError] = useState<string | null>(null);
	const [needsConfirm, setNeedsConfirm] = useState(false);
	const [loading, setLoading] = useState(false);

	useEffect(() => {
		if (isAuthenticated) {
			navigate("/dashboard", { replace: true });
		}
	}, [isAuthenticated, navigate]);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);
		setNeedsConfirm(false);
		setLoading(true);
		try {
			await login(email, password);
			toast("success", "Welcome back!", "Signed in to Success Invoice.");
			navigate("/dashboard", { replace: true });
		} catch (err) {
			if (err instanceof ApiClientError) {
				setError(err.message);
				if (err.code === "EMAIL_NOT_CONFIRMED") setNeedsConfirm(true);
			} else {
				setError("Unable to sign in. Please try again.");
			}
		} finally {
			setLoading(false);
		}
	};

	const handleResend = async () => {
		try {
			const res = await authApi.resendConfirmation(email);
			toast("info", "Confirmation email sent", res.message);
		} catch {
			toast("error", "Failed to resend confirmation email");
		}
	};

	return (
		<AuthCardLayout title="Sign in to Success Invoice" subtitle="Manage your customers, templates, and invoices">
			<form onSubmit={handleSubmit} className="space-y-4">
				{error && (
					<div className="rounded-xl bg-rose-50 border border-rose-200 px-3.5 py-2.5 text-xs text-rose-700 space-y-2">
						<p className="font-medium">{error}</p>
						{needsConfirm && (
							<button type="button" onClick={handleResend} className="underline font-semibold text-[#1D4ED8] cursor-pointer">
								Resend confirmation email
							</button>
						)}
					</div>
				)}

				<Input
					label="Email Address"
					type="email"
					required
					autoComplete="email"
					placeholder="you@company.com"
					value={email}
					onChange={(e) => setEmail(e.target.value)}
				/>
				<Input
					label="Password"
					type="password"
					required
					autoComplete="current-password"
					placeholder="••••••••"
					value={password}
					onChange={(e) => setPassword(e.target.value)}
				/>

				<div className="flex justify-end">
					<Link to="/forgot-password" className="text-xs font-semibold text-[#2563EB] hover:underline">
						Forgot password?
					</Link>
				</div>

				<Button type="submit" loading={loading} className="w-full" size="lg">
					Sign In
				</Button>

				<p className="text-center text-xs text-slate-600 pt-2">
					Don&apos;t have an account?{" "}
					<Link to="/register" className="font-bold text-[#2563EB] hover:underline">
						Create an account
					</Link>
				</p>
			</form>
		</AuthCardLayout>
	);
};

export const RegisterPage: React.FC = () => {
	const [jobOptions, setJobOptions] = useState<string[]>(DEFAULT_JOB_OPTIONS);
	const [fullName, setFullName] = useState("");
	const [selectedJob, setSelectedJob] = useState(DEFAULT_JOB_OPTIONS[0]);
	const [customJob, setCustomJob] = useState("");
	const [companyName, setCompanyName] = useState("");
	const [email, setEmail] = useState("");
	const [password, setPassword] = useState("");
	const [confirmPassword, setConfirmPassword] = useState("");
	const [error, setError] = useState<string | null>(null);
	const [successMsg, setSuccessMsg] = useState<string | null>(null);
	const [loading, setLoading] = useState(false);

	useEffect(() => {
		authApi
			.getJobOptions()
			.then((opts) => {
				if (opts.length > 0) {
					setJobOptions(opts);
					setSelectedJob(opts[0]);
				}
			})
			.catch(() => {
				// Fallback to DEFAULT_JOB_OPTIONS
			});
	}, []);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);

		if (password !== confirmPassword) {
			setError("Password and Confirm Password must match.");
			return;
		}

		const effectiveJob = selectedJob === "Other" ? customJob.trim() || "Other" : selectedJob;
		setLoading(true);
		try {
			const res = await authApi.register({
				fullName,
				jobTitle: effectiveJob,
				companyName: companyName || undefined,
				email,
				password,
				confirmPassword,
			});
			setSuccessMsg(res.message);
		} catch (err) {
			setError(err instanceof ApiClientError ? err.message : "Registration failed.");
		} finally {
			setLoading(false);
		}
	};

	if (successMsg) {
		return (
			<AuthCardLayout title="Check Your Email" subtitle="Almost ready to use Success Invoice">
				<div className="text-center space-y-4 py-2">
					<div className="mx-auto h-14 w-14 rounded-2xl bg-[#DBEAFE] text-[#2563EB] flex items-center justify-center">
						<MailCheck className="h-7 w-7" />
					</div>
					<p className="text-sm text-slate-700 leading-relaxed">{successMsg}</p>
					<Link to="/login">
						<Button className="w-full">Back to Sign In</Button>
					</Link>
				</div>
			</AuthCardLayout>
		);
	}

	return (
		<AuthCardLayout title="Create Your Account" subtitle="Start free with up to 2 custom invoice templates">
			<form onSubmit={handleSubmit} className="space-y-3.5">
				{error && <div className="rounded-xl bg-rose-50 border border-rose-200 px-3.5 py-2.5 text-xs text-rose-700 font-medium">{error}</div>}

				<Input label="Full Name" required placeholder="Jane Doe" value={fullName} onChange={(e) => setFullName(e.target.value)} />

				<Select label="Job / Role" required value={selectedJob} onChange={(e) => setSelectedJob(e.target.value)}>
					{jobOptions.map((opt) => (
						<option key={opt} value={opt}>
							{opt}
						</option>
					))}
				</Select>

				{selectedJob === "Other" && (
					<Input
						label="Specify Your Job"
						required
						placeholder="e.g., Legal Counsel"
						value={customJob}
						onChange={(e) => setCustomJob(e.target.value)}
					/>
				)}

				<Input label="Company Name (Optional)" placeholder="Acme Studio LLC" value={companyName} onChange={(e) => setCompanyName(e.target.value)} />

				<Input label="Email Address" type="email" required placeholder="jane@acme.com" value={email} onChange={(e) => setEmail(e.target.value)} />

				<Input
					label="Password"
					type="password"
					autoComplete="new-password"
					required
					hint="Min 8 chars with uppercase, lowercase, number, and symbol."
					value={password}
					onChange={(e) => setPassword(e.target.value)}
				/>

				<Input
					label="Confirm Password"
					type="password"
					autoComplete="new-password"
					required
					value={confirmPassword}
					onChange={(e) => setConfirmPassword(e.target.value)}
				/>

				<Button type="submit" loading={loading} className="w-full" size="lg">
					Create Account
				</Button>

				<p className="text-center text-xs text-slate-600 pt-1">
					Already have an account?{" "}
					<Link to="/login" className="font-bold text-[#2563EB] hover:underline">
						Sign in
					</Link>
				</p>
			</form>
		</AuthCardLayout>
	);
};

export const ConfirmEmailPage: React.FC = () => {
	const [params] = useSearchParams();
	const [status, setStatus] = useState<"loading" | "success" | "error">("loading");
	const [message, setMessage] = useState("Confirming your email address...");

	useEffect(() => {
		const userId = params.get("userId");
		const token = params.get("token");
		if (!userId || !token) {
			setStatus("error");
			setMessage("Invalid or incomplete confirmation link.");
			return;
		}

		authApi
			.confirmEmail(userId, token)
			.then((res) => {
				setStatus("success");
				setMessage(res.message);
			})
			.catch((err) => {
				setStatus("error");
				setMessage(err instanceof ApiClientError ? err.message : "Email confirmation failed.");
			});
	}, [params]);

	return (
		<AuthCardLayout title="Email Confirmation" subtitle="Account verification">
			<div className="text-center space-y-4 py-3">
				{status === "success" && (
					<div className="mx-auto h-14 w-14 rounded-2xl bg-emerald-50 text-emerald-600 flex items-center justify-center">
						<CheckCircle2 className="h-8 w-8" />
					</div>
				)}
				<p className="text-sm text-slate-700">{message}</p>
				<Link to="/login">
					<Button className="w-full">Go to Sign In</Button>
				</Link>
			</div>
		</AuthCardLayout>
	);
};

export const ForgotPasswordPage: React.FC = () => {
	const [email, setEmail] = useState("");
	const [sent, setSent] = useState(false);
	const [error, setError] = useState<string | null>(null);
	const [loading, setLoading] = useState(false);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);
		setLoading(true);
		try {
			await authApi.forgotPassword(email);
			setSent(true);
		} catch (err) {
			setError(err instanceof ApiClientError ? err.message : "Could not send password reset link. Please try again.");
		} finally {
			setLoading(false);
		}
	};

	return (
		<AuthCardLayout title="Reset Password" subtitle="We'll send a verification link to your email">
			{sent ? (
				<div className="space-y-4 text-center py-2">
					<p className="text-sm text-slate-700">
						If an active account matches <strong>{email}</strong>, a password reset link has been sent.
					</p>
					<Link to="/login">
						<Button className="w-full">Back to Sign In</Button>
					</Link>
				</div>
			) : (
				<form onSubmit={handleSubmit} className="space-y-4">
					{error && <div className="rounded-xl bg-rose-50 border border-rose-200 px-3.5 py-2.5 text-xs text-rose-700 font-medium">{error}</div>}
					<Input label="Email Address" type="email" required placeholder="you@company.com" value={email} onChange={(e) => setEmail(e.target.value)} />
					<Button type="submit" loading={loading} className="w-full">
						Send Reset Link
					</Button>
					<Link to="/login" className="inline-flex items-center justify-center gap-1.5 w-full text-xs font-semibold text-[#2563EB] hover:underline">
						<ArrowLeft className="h-3.5 w-3.5" /> Back to Sign In
					</Link>
				</form>
			)}
		</AuthCardLayout>
	);
};

export const ResetPasswordPage: React.FC = () => {
	const [params] = useSearchParams();
	const navigate = useNavigate();
	const { toast } = useToast();

	const [email, setEmail] = useState(params.get("email") || "");
	const [token] = useState(params.get("token") || "");
	const [newPassword, setNewPassword] = useState("");
	const [confirmPassword, setConfirmPassword] = useState("");
	const [error, setError] = useState<string | null>(null);
	const [loading, setLoading] = useState(false);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);
		if (newPassword !== confirmPassword) {
			setError("Passwords do not match.");
			return;
		}

		setLoading(true);
		try {
			await authApi.resetPassword({ email, token, newPassword, confirmPassword });
			toast("success", "Password reset!", "Sign in with your new password.");
			navigate("/login", { replace: true });
		} catch (err) {
			setError(err instanceof ApiClientError ? err.message : "Unable to reset password.");
		} finally {
			setLoading(false);
		}
	};

	return (
		<AuthCardLayout title="Set New Password" subtitle="Choose a strong password for your account">
			<form onSubmit={handleSubmit} className="space-y-4">
				{error && <div className="rounded-xl bg-rose-50 border border-rose-200 px-3.5 py-2.5 text-xs text-rose-700 font-medium">{error}</div>}
				<Input label="Email" type="email" required value={email} onChange={(e) => setEmail(e.target.value)} />
				<Input label="New Password" type="password" required value={newPassword} onChange={(e) => setNewPassword(e.target.value)} />
				<Input label="Confirm New Password" type="password" required value={confirmPassword} onChange={(e) => setConfirmPassword(e.target.value)} />
				<Button type="submit" loading={loading} className="w-full">
					Update Password
				</Button>
			</form>
		</AuthCardLayout>
	);
};

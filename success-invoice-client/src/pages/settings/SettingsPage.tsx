import React, { useEffect, useState } from "react";
import { Building2, ImageIcon, Save, Trash2, Upload, User } from "lucide-react";
import { authApi } from "../../api/endpoints";
import { ApiClientError } from "../../api/client";
import { useAuth } from "../../contexts/AuthContext";
import { useToast } from "../../contexts/ToastContext";
import { Button, Card, Input, Select, Textarea } from "../../components/ui/Primitives";
import { DEFAULT_CURRENCIES, normalizeCurrency } from "../../utils/currency";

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

export const SettingsPage: React.FC = () => {
	const { user, companyLogoObjectUrl, setUserProfile } = useAuth();
	const { toast } = useToast();

	const [jobOptions, setJobOptions] = useState<string[]>(DEFAULT_JOB_OPTIONS);
	const [fullName, setFullName] = useState(user?.fullName || "");
	const [selectedJob, setSelectedJob] = useState(user?.jobTitle || DEFAULT_JOB_OPTIONS[0]);
	const [customJob, setCustomJob] = useState("");
	const [companyName, setCompanyName] = useState(user?.companyName || "");
	const [companyAddress, setCompanyAddress] = useState(user?.companyAddress || "");
	const [companyPhone, setCompanyPhone] = useState(user?.companyPhone || "");
	const [companyEmail, setCompanyEmail] = useState(user?.companyEmail || "");
	const [companyTaxId, setCompanyTaxId] = useState(user?.companyTaxId || "");
	const [defaultCurrency, setDefaultCurrency] = useState(normalizeCurrency(user?.defaultCurrency, "USD"));

	const [saving, setSaving] = useState(false);
	const [uploadingLogo, setUploadingLogo] = useState(false);

	useEffect(() => {
		authApi
			.getJobOptions()
			.then((opts) => {
				if (opts.length > 0) setJobOptions(opts);
			})
			.catch(() => {});
	}, []);

	useEffect(() => {
		if (!user) return;
		setFullName(user.fullName);
		if (jobOptions.includes(user.jobTitle)) {
			setSelectedJob(user.jobTitle);
			setCustomJob("");
		} else if (user.jobTitle) {
			setSelectedJob("Other");
			setCustomJob(user.jobTitle);
		}
		setCompanyName(user.companyName || "");
		setCompanyAddress(user.companyAddress || "");
		setCompanyPhone(user.companyPhone || "");
		setCompanyEmail(user.companyEmail || "");
		setCompanyTaxId(user.companyTaxId || "");
		setDefaultCurrency(normalizeCurrency(user.defaultCurrency, "USD"));
	}, [user, jobOptions]);

	const handleSaveSettings = async (e: React.FormEvent) => {
		e.preventDefault();
		setSaving(true);
		try {
			const effectiveJob = selectedJob === "Other" ? customJob.trim() || "Other" : selectedJob;
			const updated = await authApi.updateMe({
				fullName,
				jobTitle: effectiveJob,
				companyName: companyName || null,
				companyAddress: companyAddress || null,
				companyPhone: companyPhone || null,
				companyEmail: companyEmail || null,
				companyTaxId: companyTaxId || null,
				defaultCurrency,
			});
			setUserProfile(updated);
			toast("success", "Settings saved", "Your company profile and address will appear on invoices and previews.");
		} catch (err) {
			toast("error", "Save failed", err instanceof ApiClientError ? err.message : "Unable to save settings.");
		} finally {
			setSaving(false);
		}
	};

	const handleLogoUpload = async (e: React.ChangeEvent<HTMLInputElement>) => {
		const file = e.target.files?.[0];
		e.target.value = "";
		if (!file) return;

		setUploadingLogo(true);
		try {
			const updated = await authApi.uploadCompanyLogo(file);
			setUserProfile(updated);
			toast("success", "Company logo uploaded", "Stored securely and applied across all templates and invoices.");
		} catch (err) {
			toast("error", "Upload failed", err instanceof ApiClientError ? err.message : "Could not upload company logo.");
		} finally {
			setUploadingLogo(false);
		}
	};

	const handleRemoveLogo = async () => {
		if (!window.confirm("Remove your company logo?")) return;
		setUploadingLogo(true);
		try {
			const updated = await authApi.deleteCompanyLogo();
			setUserProfile(updated);
			toast("success", "Company logo removed");
		} catch (err) {
			toast("error", "Remove failed", err instanceof ApiClientError ? err.message : "Could not remove logo.");
		} finally {
			setUploadingLogo(false);
		}
	};

	return (
		<div className="space-y-6 max-w-4xl">
			<div>
				<h1 className="text-2xl font-extrabold text-[#172554]">Settings</h1>
				<p className="text-sm text-slate-600 mt-0.5">
					Configure your company logo, company address, and account profile used across all invoice templates and generated PDFs.
				</p>
			</div>

			{/* Company Logo Card */}
			<Card className="p-6 space-y-4">
				<div className="flex items-center gap-2.5">
					<div className="h-9 w-9 rounded-xl bg-[#DBEAFE] text-[#2563EB] flex items-center justify-center">
						<ImageIcon className="h-5 w-5" />
					</div>
					<div>
						<h2 className="text-base font-bold text-[#172554]">Company Logo</h2>
						<p className="text-xs text-slate-500">
							Automatically displayed in your Invoice Template Studio, Live Invoice Preview, and generated PDFs.
						</p>
					</div>
				</div>

				<div className="flex flex-col sm:flex-row items-start sm:items-center gap-5 pt-2">
					<div className="h-28 w-48 rounded-2xl border-2 border-dashed border-[#93C5FD] bg-[#EEF6FF] flex items-center justify-center overflow-hidden p-2 shrink-0">
						{companyLogoObjectUrl ? (
							<img src={companyLogoObjectUrl} alt="Company Logo" className="max-h-full max-w-full object-contain" />
						) : (
							<div className="text-center text-xs text-slate-500 px-3">
								<ImageIcon className="h-7 w-7 mx-auto text-[#93C5FD] mb-1" />
								<span>No logo uploaded</span>
							</div>
						)}
					</div>

					<div className="space-y-2.5">
						<div className="flex flex-wrap items-center gap-2.5">
							<label className="inline-flex items-center gap-2 px-4 py-2 rounded-xl text-sm font-semibold bg-[#2563EB] text-white hover:bg-[#1D4ED8] cursor-pointer transition-colors shadow-sm">
								<Upload className="h-4 w-4" />
								<span>{uploadingLogo ? "Uploading..." : companyLogoObjectUrl ? "Change Logo" : "Upload Logo"}</span>
								<input type="file" accept="image/png,image/jpeg,image/webp" disabled={uploadingLogo} onChange={handleLogoUpload} className="hidden" />
							</label>

							{companyLogoObjectUrl && (
								<Button
									type="button"
									variant="outline"
									onClick={handleRemoveLogo}
									disabled={uploadingLogo}
									className="text-rose-600 border-rose-200 hover:bg-rose-50"
								>
									<Trash2 className="h-4 w-4" /> Remove Logo
								</Button>
							)}
						</div>
						<p className="text-xs text-slate-500">Accepted formats: PNG, JPG, or WEBP (max 2 MB). Transparent PNG recommended.</p>
					</div>
				</div>
			</Card>

			{/* Company Information & Profile Form */}
			<form onSubmit={handleSaveSettings} className="space-y-6">
				<Card className="p-6 space-y-4">
					<div className="flex items-center gap-2.5">
						<div className="h-9 w-9 rounded-xl bg-[#DBEAFE] text-[#2563EB] flex items-center justify-center">
							<Building2 className="h-5 w-5" />
						</div>
						<div>
							<h2 className="text-base font-bold text-[#172554]">Company Details & Address</h2>
							<p className="text-xs text-slate-500">
								Shown in the Company Info block and dynamic tokens (<code>{"{{company.address}}"}</code>) on invoices.
							</p>
						</div>
					</div>

					<div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
						<Input label="Company Name" placeholder="Acme Studio LLC" value={companyName} onChange={(e) => setCompanyName(e.target.value)} />
						<Input
							label="Company Tax ID / NPWP"
							placeholder="01.234.567.8-901.000"
							value={companyTaxId}
							onChange={(e) => setCompanyTaxId(e.target.value)}
						/>
						<Input
							label="Company Billing Email"
							type="email"
							placeholder="billing@company.com"
							value={companyEmail}
							onChange={(e) => setCompanyEmail(e.target.value)}
						/>
						<Input label="Company Phone" placeholder="+62 21 555 0199" value={companyPhone} onChange={(e) => setCompanyPhone(e.target.value)} />
						<Select label="Default Display Currency" value={defaultCurrency} onChange={(e) => setDefaultCurrency(e.target.value.toUpperCase())}>
							{DEFAULT_CURRENCIES.map((c) => (
								<option key={c.code} value={c.code}>
									{c.code} — {c.name} ({c.symbol})
								</option>
							))}
						</Select>
					</div>

					<Textarea
						label="Company Address"
						rows={3}
						placeholder="Jl. Jenderal Sudirman No. 10, Jakarta Selatan 12190, Indonesia"
						value={companyAddress}
						onChange={(e) => setCompanyAddress(e.target.value)}
					/>
				</Card>

				<Card className="p-6 space-y-4">
					<div className="flex items-center gap-2.5">
						<div className="h-9 w-9 rounded-xl bg-[#DBEAFE] text-[#2563EB] flex items-center justify-center">
							<User className="h-5 w-5" />
						</div>
						<div>
							<h2 className="text-base font-bold text-[#172554]">Personal Profile</h2>
							<p className="text-xs text-slate-500">Account owner details.</p>
						</div>
					</div>

					<div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
						<Input label="Full Name" required value={fullName} onChange={(e) => setFullName(e.target.value)} />
						<Select label="Job / Role" required value={selectedJob} onChange={(e) => setSelectedJob(e.target.value)}>
							{jobOptions.map((opt) => (
								<option key={opt} value={opt}>
									{opt}
								</option>
							))}
						</Select>
					</div>

					{selectedJob === "Other" && <Input label="Specify Your Job" required value={customJob} onChange={(e) => setCustomJob(e.target.value)} />}

					<div className="flex justify-end pt-2">
						<Button type="submit" loading={saving}>
							<Save className="h-4 w-4" /> Save Settings
						</Button>
					</div>
				</Card>
			</form>
		</div>
	);
};

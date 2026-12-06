import React, { useState } from "react";
import { NavLink, Outlet, useNavigate } from "react-router-dom";
import { FileText, LayoutDashboard, Users, Package, LayoutTemplate, ShieldCheck, Settings, LogOut, Menu, X, Sparkles } from "lucide-react";
import { useAuth } from "../../contexts/AuthContext";
import { Badge } from "../ui/Primitives";

export const AppShell: React.FC = () => {
	const { user, isAdmin, logout } = useAuth();
	const navigate = useNavigate();
	const [mobileOpen, setMobileOpen] = useState(false);

	const navItems = [
		{ to: "/dashboard", label: "Dashboard", icon: LayoutDashboard },
		{ to: "/customers", label: "Master Customer", icon: Users },
		{ to: "/products", label: "Master Product", icon: Package },
		{ to: "/templates", label: "Master Invoice Template", icon: LayoutTemplate },
		{ to: "/invoices", label: "Invoices", icon: FileText },
		{ to: "/settings", label: "Settings", icon: Settings },
	];

	const handleLogout = async () => {
		await logout();
		navigate("/login");
	};

	const renderSidebarContent = () => (
		<div className="flex flex-col h-full bg-white border-r border-[#DBEAFE]">
			{/* Brand */}
			<div className="px-5 py-5 border-b border-[#EEF6FF] flex items-center justify-between">
				<div className="flex items-center gap-2.5">
					<div className="h-9 w-9 rounded-xl bg-gradient-to-br from-[#93C5FD] via-[#3B82F6] to-[#1D4ED8] flex items-center justify-center text-white shadow-sm">
						<FileText className="h-5 w-5" />
					</div>
					<div>
						<p className="text-base font-extrabold tracking-tight text-[#172554] leading-tight">Success Invoice</p>
						<p className="text-[11px] font-medium text-[#3B82F6]">v1.0.0 SaaS</p>
					</div>
				</div>
				<button
					type="button"
					onClick={() => setMobileOpen(false)}
					className="lg:hidden p-1.5 rounded-lg text-slate-500 hover:bg-[#EEF6FF]"
					aria-label="Close navigation"
				>
					<X className="h-5 w-5" />
				</button>
			</div>

			{/* Nav Links */}
			<nav className="flex-1 p-3 space-y-1 overflow-y-auto" aria-label="Main navigation">
				{navItems.map(({ to, label, icon: Icon }) => (
					<NavLink
						key={to}
						to={to}
						onClick={() => setMobileOpen(false)}
						className={({ isActive }) =>
							`flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-sm font-semibold transition-all ${
								isActive
									? "bg-[#DBEAFE] text-[#172554] shadow-2xs border border-[#93C5FD]/60"
									: "text-slate-600 hover:bg-[#EEF6FF] hover:text-[#172554]"
							}`
						}
					>
						<Icon className="h-4 w-4 shrink-0 text-[#2563EB]" />
						<span className="truncate">{label}</span>
					</NavLink>
				))}

				{isAdmin && (
					<div className="pt-3 mt-3 border-t border-[#EEF6FF]">
						<p className="px-3.5 pb-1.5 text-[10px] font-bold uppercase tracking-wider text-slate-400">Administration</p>
						<NavLink
							to="/admin"
							onClick={() => setMobileOpen(false)}
							className={({ isActive }) =>
								`flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-sm font-semibold transition-all ${
									isActive ? "bg-[#172554] text-white shadow-sm" : "text-[#172554] hover:bg-[#EEF6FF]"
								}`
							}
						>
							<ShieldCheck className="h-4 w-4 shrink-0" />
							<span>Admin Dashboard</span>
						</NavLink>
					</div>
				)}
			</nav>

			{/* Plan Quota Card */}
			{user?.quota && (
				<div className="mx-3 mb-3 p-3.5 rounded-xl bg-gradient-to-br from-[#EEF6FF] to-[#DBEAFE] border border-[#BFDBFE]">
					<div className="flex items-center justify-between mb-1.5">
						<span className="inline-flex items-center gap-1 text-xs font-bold text-[#172554]">
							<Sparkles className="h-3.5 w-3.5 text-[#2563EB]" />
							{user.quota.planName}
						</span>
						<Badge variant="blue">
							{user.quota.templatesUsed}/{user.quota.maxTemplates}
						</Badge>
					</div>
					<p className="text-[11px] text-slate-600">Master Invoice Templates used</p>
					<div className="mt-2 h-1.5 w-full bg-white rounded-full overflow-hidden">
						<div
							className="h-full bg-[#3B82F6] rounded-full transition-all"
							style={{
								width: `${Math.min(100, (user.quota.templatesUsed / Math.max(1, user.quota.maxTemplates)) * 100)}%`,
							}}
						/>
					</div>
				</div>
			)}

			{/* Profile Footer */}
			<div className="p-3 border-t border-[#EEF6FF] flex items-center justify-between gap-2">
				<div className="min-w-0">
					<p className="text-xs font-bold text-[#172554] truncate">{user?.fullName}</p>
					<p className="text-[11px] text-slate-500 truncate">{user?.jobTitle}</p>
				</div>
				<button
					type="button"
					onClick={handleLogout}
					title="Sign out"
					aria-label="Sign out"
					className="p-2 rounded-xl text-slate-500 hover:bg-rose-50 hover:text-rose-600 transition-colors cursor-pointer"
				>
					<LogOut className="h-4 w-4" />
				</button>
			</div>
		</div>
	);

	return (
		<div className="min-h-screen flex bg-[#EEF6FF] text-[#172554]">
			{/* Desktop Sidebar */}
			<aside className="hidden lg:block w-64 shrink-0 sticky top-0 h-screen">{renderSidebarContent()}</aside>

			{/* Mobile Drawer */}
			{mobileOpen && (
				<div className="fixed inset-0 z-50 lg:hidden flex">
					<div className="w-72 max-w-[85vw] h-full shadow-2xl">{renderSidebarContent()}</div>
					<div className="flex-1 bg-[#172554]/40" onClick={() => setMobileOpen(false)} />
				</div>
			)}

			{/* Main Content */}
			<div className="flex-1 flex flex-col min-w-0">
				<header className="lg:hidden sticky top-0 z-30 bg-white/90 backdrop-blur border-b border-[#DBEAFE] px-4 py-3 flex items-center justify-between">
					<button
						type="button"
						onClick={() => setMobileOpen(true)}
						className="p-2 rounded-xl text-[#172554] hover:bg-[#EEF6FF]"
						aria-label="Open menu"
					>
						<Menu className="h-5 w-5" />
					</button>
					<span className="font-extrabold text-[#172554]">Success Invoice</span>
					<Badge variant="blue">
						{user?.quota.templatesUsed ?? 0}/{user?.quota.maxTemplates ?? 2}
					</Badge>
				</header>

				<main className="flex-1 p-4 sm:p-6 lg:p-8 max-w-[1440px] w-full mx-auto">
					<Outlet />
				</main>
			</div>
		</div>
	);
};

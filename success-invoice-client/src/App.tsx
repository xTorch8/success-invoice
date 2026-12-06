import React from "react";
import { BrowserRouter, Navigate, Route, Routes } from "react-router-dom";
import { AuthProvider } from "./contexts/AuthContext";
import { ToastProvider } from "./contexts/ToastContext";
import { AdminRoute, ProtectedRoute } from "./components/layout/RouteGuards";
import { AppShell } from "./components/layout/AppShell";
import { ConfirmEmailPage, ForgotPasswordPage, LoginPage, RegisterPage, ResetPasswordPage } from "./pages/auth/AuthPages";
import { DashboardPage } from "./pages/dashboard/DashboardPage";
import { CustomersPage } from "./pages/customers/CustomersPage";
import { ProductsPage } from "./pages/products/ProductsPage";
import { TemplatesPage } from "./pages/templates/TemplatesPage";
import { TemplateBuilderPage } from "./pages/templates/TemplateBuilderPage";
import { InvoicesPage } from "./pages/invoices/InvoicesPage";
import { InvoiceEditorPage } from "./pages/invoices/InvoiceEditorPage";
import { AdminDashboardPage } from "./pages/admin/AdminDashboardPage";
import { SettingsPage } from "./pages/settings/SettingsPage";

export const App: React.FC = () => (
	<ToastProvider>
		<AuthProvider>
			<BrowserRouter>
				<Routes>
					{/* Public Auth Routes */}
					<Route path="/login" element={<LoginPage />} />
					<Route path="/register" element={<RegisterPage />} />
					<Route path="/confirm-email" element={<ConfirmEmailPage />} />
					<Route path="/forgot-password" element={<ForgotPasswordPage />} />
					<Route path="/reset-password" element={<ResetPasswordPage />} />

					{/* Authenticated App Routes */}
					<Route element={<ProtectedRoute />}>
						{/* Full-bleed Canva / draw.io 2D Template Studio */}
						<Route path="/templates/new" element={<TemplateBuilderPage />} />
						<Route path="/templates/:id/edit" element={<TemplateBuilderPage />} />

						<Route element={<AppShell />}>
							<Route path="/dashboard" element={<DashboardPage />} />
							<Route path="/customers" element={<CustomersPage />} />
							<Route path="/products" element={<ProductsPage />} />
							<Route path="/templates" element={<TemplatesPage />} />
							<Route path="/invoices" element={<InvoicesPage />} />
							<Route path="/invoices/new" element={<InvoiceEditorPage />} />
							<Route path="/invoices/:id/edit" element={<InvoiceEditorPage />} />
							<Route path="/settings" element={<SettingsPage />} />

							{/* Admin-only Routes */}
							<Route element={<AdminRoute />}>
								<Route path="/admin" element={<AdminDashboardPage />} />
							</Route>
						</Route>
					</Route>

					<Route path="*" element={<Navigate to="/dashboard" replace />} />
				</Routes>
			</BrowserRouter>
		</AuthProvider>
	</ToastProvider>
);

export default App;

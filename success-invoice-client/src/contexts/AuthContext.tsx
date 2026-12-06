import React, { createContext, useCallback, useContext, useEffect, useState } from "react";
import { authApi } from "../api/endpoints";
import { registerAuthFailureHandler, setAccessToken } from "../api/client";
import type { UserProfile } from "../types/api";

interface AuthContextValue {
	user: UserProfile | null;
	companyLogoObjectUrl: string | null;
	isLoading: boolean;
	isAuthenticated: boolean;
	isAdmin: boolean;
	login: (email: string, password: string) => Promise<UserProfile>;
	logout: () => Promise<void>;
	refreshProfile: () => Promise<void>;
	setUserProfile: (profile: UserProfile) => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);
let inflightBootstrapRefresh: ReturnType<typeof authApi.refresh> | null = null;

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
	const [user, setUser] = useState<UserProfile | null>(null);
	const [companyLogoObjectUrl, setCompanyLogoObjectUrl] = useState<string | null>(null);
	const [isLoading, setIsLoading] = useState(true);

	const clearSession = useCallback(() => {
		setAccessToken(null);
		setUser(null);
		setCompanyLogoObjectUrl(null);
	}, []);

	useEffect(() => {
		registerAuthFailureHandler(clearSession);
		let active = true;
		if (!inflightBootstrapRefresh) {
			inflightBootstrapRefresh = authApi.refresh().finally(() => {
				inflightBootstrapRefresh = null;
			});
		}
		inflightBootstrapRefresh
			.then((res) => {
				if (!active) return;
				setAccessToken(res.accessToken);
				setUser(res.user);
			})
			.catch(() => {
				if (active) clearSession();
			})
			.finally(() => {
				if (active) setIsLoading(false);
			});

		return () => {
			active = false;
		};
	}, [clearSession]);

	// Fetch authenticated company logo blob whenever companyLogoUrl changes
	useEffect(() => {
		let active = true;
		let createdUrl: string | null = null;

		if (!user?.companyLogoUrl) {
			setCompanyLogoObjectUrl(null);
			return;
		}

		authApi.fetchCompanyLogoBlobUrl().then((url) => {
			if (!active) {
				if (url) URL.revokeObjectURL(url);
				return;
			}
			createdUrl = url;
			setCompanyLogoObjectUrl(url);
		});

		return () => {
			active = false;
			if (createdUrl) URL.revokeObjectURL(createdUrl);
		};
	}, [user?.companyLogoUrl]);

	const login = useCallback(async (email: string, password: string) => {
		const res = await authApi.login(email, password);
		setAccessToken(res.accessToken);
		setUser(res.user);
		return res.user;
	}, []);

	const logout = useCallback(async () => {
		try {
			await authApi.logout();
		} catch {
			// Ignore network errors during logout
		} finally {
			clearSession();
		}
	}, [clearSession]);

	const refreshProfile = useCallback(async () => {
		const profile = await authApi.me();
		setUser(profile);
	}, []);

	const setUserProfile = useCallback((profile: UserProfile) => {
		setUser(profile);
	}, []);

	const isAdmin = Boolean(user?.roles.includes("Admin"));

	return (
		<AuthContext.Provider
			value={{
				user,
				companyLogoObjectUrl,
				isLoading,
				isAuthenticated: Boolean(user),
				isAdmin,
				login,
				logout,
				refreshProfile,
				setUserProfile,
			}}
		>
			{children}
		</AuthContext.Provider>
	);
};

// eslint-disable-next-line react-refresh/only-export-components
export const useAuth = () => {
	const ctx = useContext(AuthContext);
	if (!ctx) throw new Error("useAuth must be used within AuthProvider");
	return ctx;
};

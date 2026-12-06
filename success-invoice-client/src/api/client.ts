import axios, { AxiosError, InternalAxiosRequestConfig } from 'axios';
import type { ApiError, ApiResponse, AuthTokenResponse } from '../types/api';

const baseURL = import.meta.env.VITE_API_BASE_URL || '';

export class ApiClientError extends Error {
  statusCode: number;
  code: string;
  details?: ApiError['details'];

  constructor(message: string, statusCode: number, code = 'API_ERROR', details?: ApiError['details']) {
    super(message);
    this.name = 'ApiClientError';
    this.statusCode = statusCode;
    this.code = code;
    this.details = details;
  }
}

let accessToken: string | null = null;
let refreshPromise: Promise<string | null> | null = null;
let onAuthFailure: (() => void) | null = null;

export const setAccessToken = (token: string | null) => {
  accessToken = token;
};

export const getAccessToken = () => accessToken;

export const registerAuthFailureHandler = (handler: () => void) => {
  onAuthFailure = handler;
};

export const httpClient = axios.create({
  baseURL,
  withCredentials: true,
  headers: {
    'Content-Type': 'application/json',
  },
});

httpClient.interceptors.request.use((config: InternalAxiosRequestConfig) => {
  if (accessToken) {
    config.headers.Authorization = `Bearer ${accessToken}`;
  }
  return config;
});

httpClient.interceptors.response.use(
  (res) => res,
  async (error: AxiosError<ApiResponse<unknown>>) => {
    const original = error.config as (InternalAxiosRequestConfig & { _retry?: boolean }) | undefined;
    const status = error.response?.status ?? 0;

    if (
      status === 401 &&
      original &&
      !original._retry &&
      !original.url?.includes('/api/v1/auth/login') &&
      !original.url?.includes('/api/v1/auth/refresh')
    ) {
      original._retry = true;
      try {
        if (!refreshPromise) {
          refreshPromise = axios
            .post<ApiResponse<AuthTokenResponse>>(`${baseURL}/api/v1/auth/refresh`, {}, { withCredentials: true })
            .then((r) => {
              const token = r.data?.payload?.accessToken ?? null;
              accessToken = token;
              return token;
            })
            .catch(() => {
              accessToken = null;
              return null;
            })
            .finally(() => {
              refreshPromise = null;
            });
        }

        const newToken = await refreshPromise;
        if (newToken) {
          original.headers.Authorization = `Bearer ${newToken}`;
          return httpClient(original);
        }
        onAuthFailure?.();
      } catch {
        onAuthFailure?.();
      }
    }

    const body = error.response?.data;
    if (body && typeof body === 'object' && 'is_success' in body) {
      throw new ApiClientError(
        body.message || 'Request failed.',
        body.status_code || status || 500,
        body.error?.code || 'API_ERROR',
        body.error?.details,
      );
    }

    throw new ApiClientError(
      error.message || 'Network error. Please check your connection.',
      status || 500,
      'NETWORK_ERROR',
    );
  },
);

export async function unwrap<T>(promise: Promise<{ data: ApiResponse<T> }>): Promise<T> {
  const { data } = await promise;
  if (!data.is_success) {
    throw new ApiClientError(
      data.message || 'Operation failed.',
      data.status_code || 400,
      data.error?.code || 'API_ERROR',
      data.error?.details,
    );
  }
  return data.payload;
}


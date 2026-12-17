export interface UserInfoDto {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  roles: string[];
  twoFactorEnabled: boolean;
  requiresTwoFactorSetup: boolean;
}

export interface MeResponse {
  authenticated: boolean;
  user: UserInfoDto | null;
}

export interface LoginResultDto {
  succeeded: boolean;
  requiresTwoFactor: boolean;
  requiresTwoFactorSetup: boolean;
  isLockedOut: boolean;
  emailNotConfirmed: boolean;
  user: UserInfoDto | null;
}

export interface TwoFactorSetupDto {
  sharedKey: string;
  authenticatorUri: string;
  twoFactorEnabled: boolean;
}

export interface TwoFactorRecoveryCodesDto {
  recoveryCodes: string[];
}

export class ApiError extends Error {
  status: number;
  code?: string;

  constructor(status: number, message: string, code?: string) {
    super(message);
    this.status = status;
    this.code = code;
  }
}

async function getCsrfToken(): Promise<string> {
  const res = await fetch("/api/v1/auth/csrf", {
    method: "GET",
    credentials: "include",
    cache: "no-store",
  });
  if (!res.ok) throw new ApiError(res.status, "CSRF token alınamadı.");
  const data = (await res.json()) as { token: string };
  return data.token;
}

async function postJson<TResponse>(url: string, body: unknown): Promise<TResponse> {
  const csrf = await getCsrfToken();
  const res = await fetch(url, {
    method: "POST",
    credentials: "include",
    headers: {
      "Content-Type": "application/json",
      "X-XSRF-TOKEN": csrf,
    },
    body: JSON.stringify(body),
  });

  if (!res.ok) {
    let message = "İşlem başarısız oldu.";
    let code: string | undefined;
    try {
      const err = (await res.json()) as { detail?: string; title?: string; code?: string };
      message = err.detail || err.title || message;
      code = err.code;
    } catch {
      // json parse hatası durumunda varsayılan mesaj
    }
    throw new ApiError(res.status, message, code);
  }

  if (res.status === 204) {
    return undefined as TResponse;
  }
  return (await res.json()) as TResponse;
}

export async function fetchMe(): Promise<MeResponse> {
  const res = await fetch("/api/v1/auth/me", {
    method: "GET",
    credentials: "include",
    cache: "no-store",
  });
  if (!res.ok) return { authenticated: false, user: null };
  return (await res.json()) as MeResponse;
}

export const authApi = {
  register: (data: {
    email: string;
    password: string;
    firstName: string;
    lastName: string;
    locale: string;
  }) => postJson<{ message: string }>("/api/v1/auth/register", data),

  confirmEmail: (data: { userId: string; token: string }) =>
    postJson<{ message: string }>("/api/v1/auth/confirm-email", data),

  resendConfirmation: (data: { email: string; locale: string }) =>
    postJson<{ message: string }>("/api/v1/auth/resend-confirmation", data),

  login: (data: {
    email: string;
    password: string;
    rememberMe?: boolean;
    twoFactorCode?: string;
    recoveryCode?: string;
  }) => postJson<LoginResultDto>("/api/v1/auth/login", data),

  logout: () => postJson<void>("/api/v1/auth/logout", {}),

  forgotPassword: (data: { email: string; locale: string }) =>
    postJson<{ message: string }>("/api/v1/auth/forgot-password", data),

  resetPassword: (data: { email: string; token: string; newPassword: string }) =>
    postJson<{ message: string }>("/api/v1/auth/reset-password", data),

  changePassword: (data: { currentPassword: string; newPassword: string }) =>
    postJson<void>("/api/v1/auth/change-password", data),

  getTwoFactorSetup: async (): Promise<TwoFactorSetupDto> => {
    const res = await fetch("/api/v1/auth/2fa/setup", {
      credentials: "include",
      cache: "no-store",
    });
    if (!res.ok) throw new ApiError(res.status, "2FA bilgileri alınamadı.");
    return (await res.json()) as TwoFactorSetupDto;
  },

  enableTwoFactor: (code: string) =>
    postJson<TwoFactorRecoveryCodesDto>("/api/v1/auth/2fa/enable", { code }),

  disableTwoFactor: () => postJson<void>("/api/v1/auth/2fa/disable", {}),

  regenerateRecoveryCodes: () =>
    postJson<TwoFactorRecoveryCodesDto>("/api/v1/auth/2fa/recovery-codes", {}),

  deleteOwnAccount: (password: string) =>
    postJson<void>("/api/v1/auth/delete-account", { password }),
};

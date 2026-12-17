"use client";

import { useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import QRCode from "qrcode";
import { useTranslations } from "next-intl";
import { useQueryClient } from "@tanstack/react-query";
import { useRouter } from "@/i18n/routing";
import { ApiError, authApi, TwoFactorSetupDto, UserInfoDto } from "@/lib/auth-api";

export function AccountDashboard({ user }: { user: UserInfoDto }) {
  const tAcc = useTranslations("accountPage");
  const tAuth = useTranslations("auth");
  const router = useRouter();
  const queryClient = useQueryClient();

  const [pwMsg, setPwMsg] = useState<string | null>(null);
  const [pwErr, setPwErr] = useState<string | null>(null);

  const [twoFactorSetup, setTwoFactorSetup] = useState<TwoFactorSetupDto | null>(null);
  const [qrDataUrl, setQrDataUrl] = useState<string | null>(null);
  const [totpCode, setTotpCode] = useState("");
  const [recoveryCodes, setRecoveryCodes] = useState<string[] | null>(null);
  const [tfaErr, setTfaErr] = useState<string | null>(null);

  const [deletePassword, setDeletePassword] = useState("");
  const [deleteErr, setDeleteErr] = useState<string | null>(null);

  const pwSchema = z.object({
    currentPassword: z.string().min(1, tAuth("required")),
    newPassword: z
      .string()
      .min(8, tAuth("passwordMin"))
      .regex(/[A-Z]/, tAuth("passwordMin"))
      .regex(/[a-z]/, tAuth("passwordMin"))
      .regex(/[0-9]/, tAuth("passwordMin"))
      .regex(/[^a-zA-Z0-9]/, tAuth("passwordMin")),
  });

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<z.infer<typeof pwSchema>>({ resolver: zodResolver(pwSchema) });

  useEffect(() => {
    authApi
      .getTwoFactorSetup()
      .then(async (dto) => {
        setTwoFactorSetup(dto);
        if (!dto.twoFactorEnabled && dto.authenticatorUri) {
          const url = await QRCode.toDataURL(dto.authenticatorUri, { width: 200, margin: 1 });
          setQrDataUrl(url);
        }
      })
      .catch(() => {
        // ignore
      });
  }, []);

  const onChangePassword = async (values: z.infer<typeof pwSchema>) => {
    setPwErr(null);
    setPwMsg(null);
    try {
      await authApi.changePassword(values);
      setPwMsg(tAcc("passwordUpdated"));
      reset();
    } catch (err) {
      setPwErr(err instanceof ApiError ? err.message : "Hata oluştu.");
    }
  };

  const handleEnable2fa = async () => {
    setTfaErr(null);
    try {
      const res = await authApi.enableTwoFactor(totpCode);
      setRecoveryCodes(res.recoveryCodes);
      setTwoFactorSetup((prev) => (prev ? { ...prev, twoFactorEnabled: true } : prev));
      await queryClient.invalidateQueries({ queryKey: ["auth", "me"] });
      router.refresh();
    } catch (err) {
      setTfaErr(err instanceof ApiError ? err.message : "Kod doğrulanamadı.");
    }
  };

  const handleDisable2fa = async () => {
    setTfaErr(null);
    try {
      await authApi.disableTwoFactor();
      const fresh = await authApi.getTwoFactorSetup();
      setTwoFactorSetup(fresh);
      setRecoveryCodes(null);
      const url = await QRCode.toDataURL(fresh.authenticatorUri, { width: 200, margin: 1 });
      setQrDataUrl(url);
      await queryClient.invalidateQueries({ queryKey: ["auth", "me"] });
      router.refresh();
    } catch (err) {
      setTfaErr(err instanceof ApiError ? err.message : "2FA kapatılamadı.");
    }
  };

  const handleDeleteAccount = async () => {
    setDeleteErr(null);
    if (!deletePassword) return;
    try {
      await authApi.deleteOwnAccount(deletePassword);
      await queryClient.invalidateQueries({ queryKey: ["auth", "me"] });
      router.push("/");
      router.refresh();
    } catch (err) {
      setDeleteErr(err instanceof ApiError ? err.message : "İşlem başarısız.");
    }
  };

  return (
    <div className="space-y-8">
      {/* Profil Özeti */}
      <section className="bg-white/80 border border-sage/30 rounded-xl p-6">
        <h2 className="font-serif text-2xl text-primary mb-2">
          {user.firstName} {user.lastName}
        </h2>
        <p className="text-sm text-text-muted font-sans">{user.email}</p>
        {user.requiresTwoFactorSetup && (
          <div className="mt-4 p-3 rounded-md bg-accent/15 border border-accent/30 text-sm text-accent-dark">
            {tAcc("twoFactorSetupRequired")}
          </div>
        )}
      </section>

      {/* Şifre Değiştir */}
      <section className="bg-white/80 border border-sage/30 rounded-xl p-6 space-y-4">
        <h2 className="font-serif text-xl text-primary">{tAcc("changePasswordTitle")}</h2>
        {pwMsg && <p className="text-sm text-primary bg-surface p-2.5 rounded-md">{pwMsg}</p>}
        {pwErr && <p className="text-sm text-accent-dark bg-accent/10 p-2.5 rounded-md">{pwErr}</p>}

        <form onSubmit={handleSubmit(onChangePassword)} className="space-y-3 max-w-md">
          <div>
            <label className="block text-sm text-text mb-1">{tAuth("currentPassword")}</label>
            <input
              type="password"
              {...register("currentPassword")}
              className="w-full px-3 py-2 rounded-md border border-sage/50 bg-background"
            />
            {errors.currentPassword && (
              <p className="text-xs text-accent-dark mt-1">{errors.currentPassword.message}</p>
            )}
          </div>

          <div>
            <label className="block text-sm text-text mb-1">{tAuth("newPassword")}</label>
            <input
              type="password"
              {...register("newPassword")}
              className="w-full px-3 py-2 rounded-md border border-sage/50 bg-background"
            />
            {errors.newPassword && (
              <p className="text-xs text-accent-dark mt-1">{errors.newPassword.message}</p>
            )}
          </div>

          <button
            type="submit"
            disabled={isSubmitting}
            className="px-5 py-2.5 rounded-md bg-primary text-text-on-primary text-sm font-medium hover:bg-primary-dark cursor-pointer"
          >
            {tAcc("changePasswordButton")}
          </button>
        </form>
      </section>

      {/* 2FA (TOTP) Kurulumu */}
      <section className="bg-white/80 border border-sage/30 rounded-xl p-6 space-y-4">
        <h2 className="font-serif text-xl text-primary">{tAcc("twoFactorTitle")}</h2>
        {tfaErr && <p className="text-sm text-accent-dark bg-accent/10 p-2.5 rounded-md">{tfaErr}</p>}

        {twoFactorSetup?.twoFactorEnabled ? (
          <div className="space-y-4">
            <p className="text-sm text-primary font-medium">{tAcc("twoFactorEnabled")}</p>
            {recoveryCodes && (
              <div className="p-4 rounded-md bg-surface space-y-2">
                <p className="text-xs font-medium text-text">{tAcc("recoveryCodesTitle")}</p>
                <div className="grid grid-cols-2 sm:grid-cols-4 gap-2 font-mono text-xs">
                  {recoveryCodes.map((c) => (
                    <span key={c} className="px-2 py-1 bg-background rounded border border-sage/30">
                      {c}
                    </span>
                  ))}
                </div>
              </div>
            )}
            <button
              type="button"
              onClick={handleDisable2fa}
              className="px-4 py-2 rounded-md border border-secondary text-secondary text-sm hover:bg-surface cursor-pointer"
            >
              {tAcc("twoFactorDisableBtn")}
            </button>
          </div>
        ) : (
          <div className="space-y-4">
            <p className="text-sm text-text-muted">{tAcc("twoFactorDisabled")}</p>
            {twoFactorSetup && (
              <div className="space-y-3">
                <p className="text-sm text-text">{tAcc("twoFactorScan")}</p>
                {qrDataUrl && (
                  <img
                    src={qrDataUrl}
                    alt="TOTP QR Code"
                    width={180}
                    height={180}
                    className="rounded-md border border-sage/40 bg-white p-2"
                  />
                )}
                <p className="text-xs font-mono bg-surface px-3 py-1.5 rounded inline-block">
                  {twoFactorSetup.sharedKey}
                </p>
                <div className="flex gap-3 max-w-sm pt-2">
                  <input
                    type="text"
                    inputMode="numeric"
                    value={totpCode}
                    onChange={(e) => setTotpCode(e.target.value)}
                    placeholder="123456"
                    className="flex-1 px-3 py-2 rounded-md border border-sage/50 bg-background"
                  />
                  <button
                    type="button"
                    onClick={handleEnable2fa}
                    className="px-4 py-2 rounded-md bg-primary text-text-on-primary text-sm font-medium cursor-pointer"
                  >
                    {tAcc("twoFactorEnableBtn")}
                  </button>
                </div>
              </div>
            )}
          </div>
        )}
      </section>

      {/* Hesabımı Sil (KVKK) */}
      <section className="bg-white/80 border border-accent/30 rounded-xl p-6 space-y-4">
        <h2 className="font-serif text-xl text-accent-dark">{tAcc("deleteAccountTitle")}</h2>
        <p className="text-sm text-text-muted">{tAcc("deleteAccountDesc")}</p>
        {deleteErr && <p className="text-sm text-accent-dark">{deleteErr}</p>}

        <div className="flex flex-col sm:flex-row gap-3 max-w-md">
          <input
            type="password"
            value={deletePassword}
            onChange={(e) => setDeletePassword(e.target.value)}
            placeholder={tAuth("password")}
            className="flex-1 px-3 py-2 rounded-md border border-sage/50 bg-background"
          />
          <button
            type="button"
            onClick={handleDeleteAccount}
            className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium hover:bg-accent-dark cursor-pointer"
          >
            {tAcc("deleteAccountButton")}
          </button>
        </div>
      </section>
    </div>
  );
}

"use client";

import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { addressesApi } from "@/lib/commerce-api";

export function AddressesClient() {
  const t = useTranslations("addressesPage");
  const tChk = useTranslations("checkoutPage");
  const queryClient = useQueryClient();

  const { data: addresses = [] } = useQuery({
    queryKey: ["addresses"],
    queryFn: addressesApi.list,
  });

  const [form, setForm] = useState({
    firstName: "",
    lastName: "",
    phone: "",
    addressLine1: "",
    city: "",
    district: "",
    isDefault: true,
  });

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    await addressesApi.create(form);
    setForm({ firstName: "", lastName: "", phone: "", addressLine1: "", city: "", district: "", isDefault: false });
    await queryClient.invalidateQueries({ queryKey: ["addresses"] });
  };

  const handleDelete = async (id: string) => {
    await addressesApi.remove(id);
    await queryClient.invalidateQueries({ queryKey: ["addresses"] });
  };

  return (
    <div className="space-y-8">
      <form onSubmit={handleSave} className="bg-white/80 border border-sage/30 rounded-xl p-6 space-y-4">
        <h2 className="font-serif text-xl text-primary">{t("addTitle")}</h2>
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
          <input required placeholder={tChk("firstName")} value={form.firstName} onChange={(e) => setForm({ ...form, firstName: e.target.value })} className="px-3 py-2 rounded-md border border-sage/50 bg-background" />
          <input required placeholder={tChk("lastName")} value={form.lastName} onChange={(e) => setForm({ ...form, lastName: e.target.value })} className="px-3 py-2 rounded-md border border-sage/50 bg-background" />
          <input required placeholder={tChk("phone")} value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} className="px-3 py-2 rounded-md border border-sage/50 bg-background" />
          <input required placeholder={tChk("city")} value={form.city} onChange={(e) => setForm({ ...form, city: e.target.value })} className="px-3 py-2 rounded-md border border-sage/50 bg-background" />
          <input required placeholder={tChk("district")} value={form.district} onChange={(e) => setForm({ ...form, district: e.target.value })} className="px-3 py-2 rounded-md border border-sage/50 bg-background" />
          <input required placeholder={tChk("addressLine1")} value={form.addressLine1} onChange={(e) => setForm({ ...form, addressLine1: e.target.value })} className="sm:col-span-2 px-3 py-2 rounded-md border border-sage/50 bg-background" />
        </div>
        <button type="submit" className="px-5 py-2.5 rounded-md bg-primary text-text-on-primary text-sm cursor-pointer">
          {t("saveButton")}
        </button>
      </form>

      <div className="space-y-3">
        {addresses.length === 0 ? (
          <p className="text-sm text-text-muted">{t("empty")}</p>
        ) : (
          addresses.map((a) => (
            <div key={a.id} className="bg-white/80 border border-sage/30 rounded-xl p-5 flex justify-between items-center">
              <div>
                <p className="font-medium text-primary">
                  {a.firstName} {a.lastName} {a.isDefault && <span className="text-xs bg-surface px-2 py-0.5 rounded">{t("defaultBadge")}</span>}
                </p>
                <p className="text-sm text-text-muted">{a.addressLine1}, {a.district} / {a.city}</p>
              </div>
              <button type="button" onClick={() => handleDelete(a.id)} className="text-xs text-accent-dark underline cursor-pointer">
                {t("deleteButton")}
              </button>
            </div>
          ))
        )}
      </div>
    </div>
  );
}

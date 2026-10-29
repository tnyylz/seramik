/**
 * Kök layout — yalnızca çocukları iletir.
 * html/body, <head> ve dil meta etiketleri [locale]/layout.tsx'te yönetilir.
 * Bu dosya App Router'ın zorunlu kök layout'udur; içeriği minimumda tutulur.
 */
export default function RootLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return children;
}

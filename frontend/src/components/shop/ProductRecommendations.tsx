import { fetchProductRecommendations } from "@/lib/catalog-api";
import { ProductCard } from "./ProductCard";

export async function ProductRecommendations({
  productId,
  locale,
}: {
  productId: string;
  locale: string;
}) {
  const { similarProducts, alsoBoughtProducts } = await fetchProductRecommendations(
    productId,
    locale
  );

  if (similarProducts.length === 0 && alsoBoughtProducts.length === 0) {
    return null;
  }

  return (
    <div className="space-y-12 mt-12">
      {similarProducts.length > 0 && (
        <section className="pt-8 border-t border-sage/30">
          <h2 className="font-serif text-2xl sm:text-3xl text-primary mb-6">
            {locale === "en" ? "Similar Products" : "Benzer Ürünler"}
          </h2>
          <div className="grid grid-cols-2 md:grid-cols-4 gap-5">
            {similarProducts.map((item) => (
              <ProductCard key={item.id} product={item} locale={locale} />
            ))}
          </div>
        </section>
      )}

      {alsoBoughtProducts.length > 0 && (
        <section className="pt-8 border-t border-sage/30">
          <h2 className="font-serif text-2xl sm:text-3xl text-primary mb-6">
            {locale === "en"
              ? "Customers Also Added to Cart"
              : "Bunu Alanlar Şunları da Sepetine Ekledi"}
          </h2>
          <div className="grid grid-cols-2 md:grid-cols-4 gap-5">
            {alsoBoughtProducts.map((item) => (
              <ProductCard key={item.id} product={item} locale={locale} />
            ))}
          </div>
        </section>
      )}
    </div>
  );
}

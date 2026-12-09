CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_history PRIMARY KEY (migration_id)
);

START TRANSACTION;
CREATE EXTENSION IF NOT EXISTS btree_gist;

CREATE TABLE addresses (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    first_name character varying(100) NOT NULL,
    last_name character varying(100) NOT NULL,
    phone character varying(30) NOT NULL,
    address_line1 character varying(300) NOT NULL,
    address_line2 character varying(300),
    city character varying(100) NOT NULL,
    district character varying(100) NOT NULL,
    postal_code character varying(20),
    country character varying(100) NOT NULL,
    is_default boolean NOT NULL,
    is_deleted boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_addresses PRIMARY KEY (id)
);

CREATE TABLE audit_logs (
    id uuid NOT NULL,
    actor_id uuid,
    actor_email character varying(256),
    action character varying(100) NOT NULL,
    entity_type character varying(100) NOT NULL,
    entity_id character varying(100) NOT NULL,
    old_values jsonb,
    new_values jsonb,
    ip_address character varying(50),
    user_agent character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_audit_logs PRIMARY KEY (id)
);

CREATE TABLE back_in_stock_subscriptions (
    id uuid NOT NULL,
    product_id uuid NOT NULL,
    product_variant_id uuid,
    user_id uuid,
    guest_email character varying(256),
    is_notified boolean NOT NULL,
    notified_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_back_in_stock_subscriptions PRIMARY KEY (id)
);

CREATE TABLE blog_posts (
    id uuid NOT NULL,
    author_id uuid NOT NULL,
    featured_image_storage_key character varying(500),
    is_published boolean NOT NULL,
    published_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_blog_posts PRIMARY KEY (id)
);

CREATE TABLE carts (
    id uuid NOT NULL,
    user_id uuid,
    guest_token character varying(128),
    expires_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_carts PRIMARY KEY (id)
);

CREATE TABLE categories (
    id uuid NOT NULL,
    parent_category_id uuid,
    image_storage_key character varying(500),
    sort_order integer NOT NULL,
    is_active boolean NOT NULL,
    is_deleted boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_categories PRIMARY KEY (id),
    CONSTRAINT fk_categories_categories_parent_category_id FOREIGN KEY (parent_category_id) REFERENCES categories (id) ON DELETE RESTRICT
);

CREATE TABLE collections (
    id uuid NOT NULL,
    slug character varying(150) NOT NULL,
    is_active boolean NOT NULL,
    sort_order integer NOT NULL,
    is_deleted boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_collections PRIMARY KEY (id)
);

CREATE TABLE consent_records (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    consent_type character varying(50) NOT NULL,
    consent_version character varying(20) NOT NULL,
    is_granted boolean NOT NULL,
    ip_address character varying(50),
    user_agent character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_consent_records PRIMARY KEY (id)
);

CREATE TABLE custom_order_requests (
    id uuid NOT NULL,
    user_id uuid,
    guest_email character varying(256),
    guest_name character varying(150),
    guest_phone character varying(30),
    description text NOT NULL,
    status character varying(50) NOT NULL,
    linked_order_id uuid,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_custom_order_requests PRIMARY KEY (id)
);

CREATE TABLE discount_codes (
    id uuid NOT NULL,
    code character varying(50) NOT NULL,
    discount_type character varying(50) NOT NULL,
    value numeric(12,2) NOT NULL,
    currency character varying(3) NOT NULL,
    min_order_amount numeric(12,2),
    max_usage_count integer,
    usage_count integer NOT NULL,
    valid_from timestamp with time zone,
    valid_until timestamp with time zone,
    is_active boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_discount_codes PRIMARY KEY (id),
    CONSTRAINT "CK_discount_code_dates" CHECK (valid_until IS NULL OR valid_from IS NULL OR valid_from < valid_until),
    CONSTRAINT "CK_discount_code_usage_count_non_negative" CHECK (usage_count >= 0),
    CONSTRAINT "CK_discount_code_usage_within_limit" CHECK (max_usage_count IS NULL OR usage_count <= max_usage_count),
    CONSTRAINT "CK_discount_code_value_positive" CHECK (value > 0)
);

CREATE TABLE email_outboxes (
    id uuid NOT NULL,
    to_address character varying(256) NOT NULL,
    subject character varying(300) NOT NULL,
    html_body text NOT NULL,
    plain_text_body text,
    sensitive_payload_protected text,
    locale character varying(10) NOT NULL,
    status character varying(50) NOT NULL,
    attempts integer NOT NULL,
    last_attempt_at timestamp with time zone,
    scheduled_at timestamp with time zone,
    sent_at timestamp with time zone,
    last_error text,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_email_outboxes PRIMARY KEY (id)
);

CREATE TABLE favorites (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    product_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_favorites PRIMARY KEY (id)
);

CREATE TABLE gallery_items (
    id uuid NOT NULL,
    storage_key character varying(500) NOT NULL,
    sort_order integer NOT NULL,
    is_published boolean NOT NULL,
    is_deleted boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_gallery_items PRIMARY KEY (id)
);

CREATE TABLE gift_cards (
    id uuid NOT NULL,
    issued_to_user_id uuid,
    order_id uuid,
    code_hash character varying(128) NOT NULL,
    last_four_chars character varying(4) NOT NULL,
    hmac_key_version smallint NOT NULL DEFAULT 1,
    initial_balance numeric(12,2) NOT NULL,
    current_balance numeric(12,2) NOT NULL,
    currency character varying(3) NOT NULL,
    status character varying(50) NOT NULL,
    is_active boolean NOT NULL,
    expires_at timestamp with time zone,
    recipient_email character varying(256),
    recipient_name character varying(150),
    message character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_gift_cards PRIMARY KEY (id),
    CONSTRAINT "CK_gift_card_current_balance_non_negative" CHECK (current_balance >= 0),
    CONSTRAINT "CK_gift_card_current_balance_within_initial" CHECK (current_balance <= initial_balance),
    CONSTRAINT "CK_gift_card_initial_balance_positive" CHECK (initial_balance > 0)
);

CREATE TABLE locations (
    id uuid NOT NULL,
    name character varying(150) NOT NULL,
    address character varying(300) NOT NULL,
    city character varying(100) NOT NULL,
    is_active boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_locations PRIMARY KEY (id)
);

CREATE TABLE orders (
    id uuid NOT NULL,
    user_id uuid,
    custom_order_request_id uuid,
    order_number character varying(50) NOT NULL,
    status character varying(50) NOT NULL,
    contact_email character varying(256) NOT NULL,
    contact_phone character varying(30) NOT NULL,
    subtotal numeric(12,2) NOT NULL,
    shipping_cost numeric(12,2) NOT NULL,
    discount_amount numeric(12,2) NOT NULL,
    gift_card_amount numeric(12,2) NOT NULL,
    total_amount numeric(12,2) NOT NULL,
    currency character varying(3) NOT NULL,
    is_gift_wrapped boolean NOT NULL,
    gift_note character varying(500),
    shipping_first_name character varying(100) NOT NULL,
    shipping_last_name character varying(100) NOT NULL,
    shipping_phone character varying(30) NOT NULL,
    shipping_address_line1 character varying(300) NOT NULL,
    shipping_address_line2 character varying(300),
    shipping_city character varying(100) NOT NULL,
    shipping_district character varying(100) NOT NULL,
    shipping_postal_code character varying(20),
    shipping_country character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_orders PRIMARY KEY (id),
    CONSTRAINT "CK_order_discount_amount_non_negative" CHECK (discount_amount >= 0),
    CONSTRAINT "CK_order_gift_card_amount_non_negative" CHECK (gift_card_amount >= 0),
    CONSTRAINT "CK_order_shipping_cost_non_negative" CHECK (shipping_cost >= 0),
    CONSTRAINT "CK_order_subtotal_non_negative" CHECK (subtotal >= 0),
    CONSTRAINT "CK_order_total_amount_non_negative" CHECK (total_amount >= 0)
);

CREATE TABLE pages (
    id uuid NOT NULL,
    slug character varying(150) NOT NULL,
    is_published boolean NOT NULL,
    published_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_pages PRIMARY KEY (id)
);

CREATE TABLE payments (
    id uuid NOT NULL,
    order_id uuid,
    booking_id uuid,
    amount numeric(12,2) NOT NULL,
    currency character varying(3) NOT NULL,
    status character varying(50) NOT NULL,
    provider character varying(50) NOT NULL,
    iyzico_token character varying(200),
    iyzico_payment_id character varying(100),
    conversation_id character varying(100) NOT NULL,
    failure_reason character varying(500),
    paid_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_payments PRIMARY KEY (id),
    CONSTRAINT "CK_payment_amount_positive" CHECK (amount > 0),
    CONSTRAINT "CK_payment_order_xor_booking" CHECK (num_nonnulls(order_id, booking_id) = 1)
);

CREATE TABLE reviews (
    id uuid NOT NULL,
    product_id uuid NOT NULL,
    user_id uuid NOT NULL,
    order_item_id uuid,
    rating integer NOT NULL,
    title character varying(200),
    body text NOT NULL,
    status character varying(50) NOT NULL,
    reviewed_by_admin_id uuid,
    reviewed_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_reviews PRIMARY KEY (id),
    CONSTRAINT "CK_review_rating_range" CHECK (rating >= 1 AND rating <= 5)
);

CREATE TABLE roles (
    id uuid NOT NULL,
    name character varying(256),
    normalized_name character varying(256),
    concurrency_stamp text,
    CONSTRAINT pk_roles PRIMARY KEY (id)
);

CREATE TABLE site_settings (
    id uuid NOT NULL,
    key character varying(150) NOT NULL,
    value text NOT NULL,
    description character varying(500),
    updated_by_admin_id uuid,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_site_settings PRIMARY KEY (id)
);

CREATE TABLE stock_items (
    id uuid NOT NULL,
    product_id uuid,
    product_variant_id uuid,
    quantity_on_hand integer NOT NULL,
    quantity_reserved integer NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_stock_items PRIMARY KEY (id),
    CONSTRAINT "CK_stock_item_quantity_on_hand_non_negative" CHECK (quantity_on_hand >= 0),
    CONSTRAINT "CK_stock_item_quantity_reserved_non_negative" CHECK (quantity_reserved >= 0),
    CONSTRAINT "CK_stock_item_quantity_reserved_within_on_hand" CHECK (quantity_reserved <= quantity_on_hand)
);

CREATE TABLE tags (
    id uuid NOT NULL,
    name character varying(100) NOT NULL,
    slug character varying(120) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_tags PRIMARY KEY (id)
);

CREATE TABLE users (
    id uuid NOT NULL,
    first_name character varying(100) NOT NULL,
    last_name character varying(100) NOT NULL,
    avatar_storage_key character varying(500),
    is_deleted boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    user_name character varying(256),
    normalized_user_name character varying(256),
    email character varying(256),
    normalized_email character varying(256),
    email_confirmed boolean NOT NULL,
    password_hash text,
    security_stamp text,
    concurrency_stamp text,
    phone_number text,
    phone_number_confirmed boolean NOT NULL,
    two_factor_enabled boolean NOT NULL,
    lockout_end timestamp with time zone,
    lockout_enabled boolean NOT NULL,
    access_failed_count integer NOT NULL,
    CONSTRAINT pk_users PRIMARY KEY (id)
);

CREATE TABLE blog_post_translations (
    id uuid NOT NULL,
    blog_post_id uuid NOT NULL,
    locale character varying(10) NOT NULL,
    title character varying(250) NOT NULL,
    slug character varying(300) NOT NULL,
    excerpt character varying(500),
    body text NOT NULL,
    meta_title character varying(300),
    meta_description character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_blog_post_translations PRIMARY KEY (id),
    CONSTRAINT fk_blog_post_translations_blog_posts_blog_post_id FOREIGN KEY (blog_post_id) REFERENCES blog_posts (id) ON DELETE RESTRICT
);

CREATE TABLE cart_items (
    id uuid NOT NULL,
    cart_id uuid NOT NULL,
    product_id uuid NOT NULL,
    product_variant_id uuid,
    quantity integer NOT NULL,
    unit_price_snapshot numeric(12,2) NOT NULL,
    currency character varying(3) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_cart_items PRIMARY KEY (id),
    CONSTRAINT "CK_cart_item_quantity_positive" CHECK (quantity > 0),
    CONSTRAINT "CK_cart_item_unit_price_non_negative" CHECK (unit_price_snapshot >= 0),
    CONSTRAINT fk_cart_items_carts_cart_id FOREIGN KEY (cart_id) REFERENCES carts (id) ON DELETE CASCADE
);

CREATE TABLE category_translations (
    id uuid NOT NULL,
    category_id uuid NOT NULL,
    locale character varying(10) NOT NULL,
    name character varying(200) NOT NULL,
    slug character varying(250) NOT NULL,
    description text,
    meta_title character varying(300),
    meta_description character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_category_translations PRIMARY KEY (id),
    CONSTRAINT fk_category_translations_categories_category_id FOREIGN KEY (category_id) REFERENCES categories (id) ON DELETE RESTRICT
);

CREATE TABLE products (
    id uuid NOT NULL,
    category_id uuid NOT NULL,
    product_type character varying(50) NOT NULL,
    pre_order_enabled boolean NOT NULL,
    estimated_production_days integer,
    base_price numeric(12,2) NOT NULL,
    currency character varying(3) NOT NULL,
    sort_order integer NOT NULL,
    is_active boolean NOT NULL,
    is_deleted boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_products PRIMARY KEY (id),
    CONSTRAINT "CK_product_base_price_non_negative" CHECK (base_price >= 0),
    CONSTRAINT "CK_product_production_days_positive" CHECK (estimated_production_days IS NULL OR estimated_production_days > 0),
    CONSTRAINT fk_products_categories_category_id FOREIGN KEY (category_id) REFERENCES categories (id) ON DELETE RESTRICT
);

CREATE TABLE collection_translations (
    id uuid NOT NULL,
    collection_id uuid NOT NULL,
    locale character varying(10) NOT NULL,
    name character varying(200) NOT NULL,
    description text,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_collection_translations PRIMARY KEY (id),
    CONSTRAINT fk_collection_translations_collections_collection_id FOREIGN KEY (collection_id) REFERENCES collections (id) ON DELETE RESTRICT
);

CREATE TABLE custom_order_attachments (
    id uuid NOT NULL,
    custom_order_request_id uuid NOT NULL,
    storage_key character varying(500) NOT NULL,
    original_file_name character varying(255) NOT NULL,
    content_type character varying(100) NOT NULL,
    file_size_bytes bigint NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_custom_order_attachments PRIMARY KEY (id),
    CONSTRAINT fk_custom_order_attachments_custom_order_requests_custom_order FOREIGN KEY (custom_order_request_id) REFERENCES custom_order_requests (id) ON DELETE RESTRICT
);

CREATE TABLE custom_order_quotes (
    id uuid NOT NULL,
    custom_order_request_id uuid NOT NULL,
    quote_number character varying(50) NOT NULL,
    amount numeric(12,2) NOT NULL,
    currency character varying(3) NOT NULL,
    valid_until timestamp with time zone NOT NULL,
    note text,
    status character varying(50) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_custom_order_quotes PRIMARY KEY (id),
    CONSTRAINT "CK_custom_order_quote_amount_positive" CHECK (amount > 0),
    CONSTRAINT fk_custom_order_quotes_custom_order_requests_custom_order_requ FOREIGN KEY (custom_order_request_id) REFERENCES custom_order_requests (id) ON DELETE RESTRICT
);

CREATE TABLE custom_order_status_histories (
    id uuid NOT NULL,
    custom_order_request_id uuid NOT NULL,
    from_status character varying(50) NOT NULL,
    to_status character varying(50) NOT NULL,
    note character varying(500),
    actor_id uuid,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_custom_order_status_histories PRIMARY KEY (id),
    CONSTRAINT fk_custom_order_status_histories_custom_order_requests_custom_ FOREIGN KEY (custom_order_request_id) REFERENCES custom_order_requests (id) ON DELETE RESTRICT
);

CREATE TABLE discount_redemptions (
    id uuid NOT NULL,
    discount_code_id uuid NOT NULL,
    order_id uuid NOT NULL,
    user_id uuid,
    discount_amount numeric(12,2) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_discount_redemptions PRIMARY KEY (id),
    CONSTRAINT "CK_discount_redemption_amount_positive" CHECK (discount_amount > 0),
    CONSTRAINT fk_discount_redemptions_discount_codes_discount_code_id FOREIGN KEY (discount_code_id) REFERENCES discount_codes (id) ON DELETE RESTRICT
);

CREATE TABLE gallery_item_translations (
    id uuid NOT NULL,
    gallery_item_id uuid NOT NULL,
    locale character varying(10) NOT NULL,
    title character varying(200) NOT NULL,
    caption character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_gallery_item_translations PRIMARY KEY (id),
    CONSTRAINT fk_gallery_item_translations_gallery_items_gallery_item_id FOREIGN KEY (gallery_item_id) REFERENCES gallery_items (id) ON DELETE RESTRICT
);

CREATE TABLE gift_card_transactions (
    id uuid NOT NULL,
    gift_card_id uuid NOT NULL,
    order_id uuid,
    transaction_type character varying(50) NOT NULL,
    amount numeric(12,2) NOT NULL,
    balance_after numeric(12,2) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_gift_card_transactions PRIMARY KEY (id),
    CONSTRAINT "CK_gift_card_transaction_amount_positive" CHECK (amount > 0),
    CONSTRAINT "CK_gift_card_transaction_balance_after_non_negative" CHECK (balance_after >= 0),
    CONSTRAINT fk_gift_card_transactions_gift_cards_gift_card_id FOREIGN KEY (gift_card_id) REFERENCES gift_cards (id) ON DELETE RESTRICT
);

CREATE TABLE services (
    id uuid NOT NULL,
    location_id uuid,
    payment_mode character varying(50) NOT NULL,
    deposit_type character varying(50),
    deposit_amount numeric(12,2),
    price numeric(12,2) NOT NULL,
    currency character varying(3) NOT NULL,
    requires_approval boolean NOT NULL,
    cancellation_hours integer NOT NULL,
    default_capacity integer NOT NULL,
    duration_minutes integer NOT NULL,
    is_active boolean NOT NULL,
    sort_order integer NOT NULL,
    is_deleted boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_services PRIMARY KEY (id),
    CONSTRAINT "CK_service_cancellation_hours_non_negative" CHECK (cancellation_hours >= 0),
    CONSTRAINT "CK_service_default_capacity_positive" CHECK (default_capacity > 0),
    CONSTRAINT "CK_service_deposit_amount_non_negative" CHECK (deposit_amount IS NULL OR deposit_amount >= 0),
    CONSTRAINT "CK_service_duration_positive" CHECK (duration_minutes > 0),
    CONSTRAINT "CK_service_price_non_negative" CHECK (price >= 0),
    CONSTRAINT fk_services_locations_location_id FOREIGN KEY (location_id) REFERENCES locations (id) ON DELETE RESTRICT
);

CREATE TABLE order_items (
    id uuid NOT NULL,
    order_id uuid NOT NULL,
    item_kind character varying(50) NOT NULL,
    product_id uuid,
    product_variant_id uuid,
    gift_card_id uuid,
    gift_card_recipient_email character varying(256),
    gift_card_recipient_name character varying(150),
    gift_card_message character varying(500),
    product_name_snapshot character varying(250) NOT NULL,
    variant_name_snapshot character varying(200),
    image_url_snapshot character varying(500),
    unit_price_snapshot numeric(12,2) NOT NULL,
    currency character varying(3) NOT NULL,
    quantity integer NOT NULL,
    total_price numeric(12,2) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_order_items PRIMARY KEY (id),
    CONSTRAINT "CK_order_item_quantity_positive" CHECK (quantity > 0),
    CONSTRAINT "CK_order_item_total_price_non_negative" CHECK (total_price >= 0),
    CONSTRAINT "CK_order_item_unit_price_non_negative" CHECK (unit_price_snapshot >= 0),
    CONSTRAINT fk_order_items_orders_order_id FOREIGN KEY (order_id) REFERENCES orders (id) ON DELETE RESTRICT
);

CREATE TABLE order_status_histories (
    id uuid NOT NULL,
    order_id uuid NOT NULL,
    from_status character varying(50) NOT NULL,
    to_status character varying(50) NOT NULL,
    note character varying(500),
    actor_id uuid,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_order_status_histories PRIMARY KEY (id),
    CONSTRAINT fk_order_status_histories_orders_order_id FOREIGN KEY (order_id) REFERENCES orders (id) ON DELETE RESTRICT
);

CREATE TABLE shipments (
    id uuid NOT NULL,
    order_id uuid NOT NULL,
    carrier_name character varying(100) NOT NULL,
    tracking_number character varying(100) NOT NULL,
    tracking_url character varying(500),
    status character varying(50) NOT NULL,
    shipped_at timestamp with time zone,
    delivered_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_shipments PRIMARY KEY (id),
    CONSTRAINT fk_shipments_orders_order_id FOREIGN KEY (order_id) REFERENCES orders (id) ON DELETE RESTRICT
);

CREATE TABLE page_translations (
    id uuid NOT NULL,
    page_id uuid NOT NULL,
    locale character varying(10) NOT NULL,
    title character varying(250) NOT NULL,
    body text NOT NULL,
    meta_title character varying(300),
    meta_description character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_page_translations PRIMARY KEY (id),
    CONSTRAINT fk_page_translations_pages_page_id FOREIGN KEY (page_id) REFERENCES pages (id) ON DELETE RESTRICT
);

CREATE TABLE payment_events (
    id uuid NOT NULL,
    payment_id uuid NOT NULL,
    event_type character varying(100) NOT NULL,
    raw_payload text NOT NULL,
    remote_ip character varying(50),
    received_at timestamp with time zone NOT NULL,
    processed_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_payment_events PRIMARY KEY (id),
    CONSTRAINT fk_payment_events_payments_payment_id FOREIGN KEY (payment_id) REFERENCES payments (id) ON DELETE RESTRICT
);

CREATE TABLE payment_refunds (
    id uuid NOT NULL,
    payment_id uuid NOT NULL,
    amount numeric(12,2) NOT NULL,
    status character varying(50) NOT NULL,
    iyzico_refund_reference character varying(100),
    reason character varying(500),
    requested_by_user_id uuid,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_payment_refunds PRIMARY KEY (id),
    CONSTRAINT "CK_payment_refund_amount_positive" CHECK (amount > 0),
    CONSTRAINT fk_payment_refunds_payments_payment_id FOREIGN KEY (payment_id) REFERENCES payments (id) ON DELETE RESTRICT
);

CREATE TABLE review_images (
    id uuid NOT NULL,
    review_id uuid NOT NULL,
    storage_key character varying(500) NOT NULL,
    alt_text character varying(200),
    sort_order integer NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_review_images PRIMARY KEY (id),
    CONSTRAINT fk_review_images_reviews_review_id FOREIGN KEY (review_id) REFERENCES reviews (id) ON DELETE RESTRICT
);

CREATE TABLE role_claims (
    id integer GENERATED BY DEFAULT AS IDENTITY,
    role_id uuid NOT NULL,
    claim_type text,
    claim_value text,
    CONSTRAINT pk_role_claims PRIMARY KEY (id),
    CONSTRAINT fk_role_claims_roles_role_id FOREIGN KEY (role_id) REFERENCES roles (id) ON DELETE RESTRICT
);

CREATE TABLE stock_movements (
    id uuid NOT NULL,
    stock_item_id uuid NOT NULL,
    movement_type character varying(50) NOT NULL,
    quantity integer NOT NULL,
    reference_id uuid,
    reference_type character varying(100),
    note character varying(500),
    actor_id uuid,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_stock_movements PRIMARY KEY (id),
    CONSTRAINT "CK_stock_movement_quantity_non_zero" CHECK (quantity <> 0),
    CONSTRAINT fk_stock_movements_stock_items_stock_item_id FOREIGN KEY (stock_item_id) REFERENCES stock_items (id) ON DELETE RESTRICT
);

CREATE TABLE stock_reservations (
    id uuid NOT NULL,
    stock_item_id uuid NOT NULL,
    cart_id uuid,
    order_id uuid,
    quantity integer NOT NULL,
    is_exclusive boolean NOT NULL,
    status character varying(50) NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_stock_reservations PRIMARY KEY (id),
    CONSTRAINT "CK_stock_reservation_quantity_positive" CHECK (quantity > 0),
    CONSTRAINT fk_stock_reservations_stock_items_stock_item_id FOREIGN KEY (stock_item_id) REFERENCES stock_items (id) ON DELETE RESTRICT
);

CREATE TABLE user_claims (
    id integer GENERATED BY DEFAULT AS IDENTITY,
    user_id uuid NOT NULL,
    claim_type text,
    claim_value text,
    CONSTRAINT pk_user_claims PRIMARY KEY (id),
    CONSTRAINT fk_user_claims_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE TABLE user_logins (
    login_provider text NOT NULL,
    provider_key text NOT NULL,
    provider_display_name text,
    user_id uuid NOT NULL,
    CONSTRAINT pk_user_logins PRIMARY KEY (login_provider, provider_key),
    CONSTRAINT fk_user_logins_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE TABLE user_roles (
    user_id uuid NOT NULL,
    role_id uuid NOT NULL,
    CONSTRAINT pk_user_roles PRIMARY KEY (user_id, role_id),
    CONSTRAINT fk_user_roles_roles_role_id FOREIGN KEY (role_id) REFERENCES roles (id) ON DELETE RESTRICT,
    CONSTRAINT fk_user_roles_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE TABLE user_tokens (
    user_id uuid NOT NULL,
    login_provider text NOT NULL,
    name text NOT NULL,
    value text,
    CONSTRAINT pk_user_tokens PRIMARY KEY (user_id, login_provider, name),
    CONSTRAINT fk_user_tokens_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE TABLE collection_products (
    collection_id uuid NOT NULL,
    product_id uuid NOT NULL,
    sort_order integer NOT NULL,
    CONSTRAINT pk_collection_products PRIMARY KEY (collection_id, product_id),
    CONSTRAINT fk_collection_products_collections_collection_id FOREIGN KEY (collection_id) REFERENCES collections (id) ON DELETE RESTRICT,
    CONSTRAINT fk_collection_products_products_product_id FOREIGN KEY (product_id) REFERENCES products (id) ON DELETE RESTRICT
);

CREATE TABLE product_tags (
    product_id uuid NOT NULL,
    tag_id uuid NOT NULL,
    CONSTRAINT pk_product_tags PRIMARY KEY (product_id, tag_id),
    CONSTRAINT fk_product_tags_products_product_id FOREIGN KEY (product_id) REFERENCES products (id) ON DELETE RESTRICT,
    CONSTRAINT fk_product_tags_tags_tag_id FOREIGN KEY (tag_id) REFERENCES tags (id) ON DELETE RESTRICT
);

CREATE TABLE product_translations (
    id uuid NOT NULL,
    product_id uuid NOT NULL,
    locale character varying(10) NOT NULL,
    name character varying(250) NOT NULL,
    slug character varying(300) NOT NULL,
    description text,
    meta_title character varying(300),
    meta_description character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_product_translations PRIMARY KEY (id),
    CONSTRAINT fk_product_translations_products_product_id FOREIGN KEY (product_id) REFERENCES products (id) ON DELETE RESTRICT
);

CREATE TABLE product_variants (
    id uuid NOT NULL,
    product_id uuid NOT NULL,
    sku character varying(100) NOT NULL,
    option_name character varying(100) NOT NULL,
    option_value character varying(100) NOT NULL,
    price numeric(12,2) NOT NULL,
    currency character varying(3) NOT NULL,
    is_active boolean NOT NULL,
    sort_order integer NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_product_variants PRIMARY KEY (id),
    CONSTRAINT "CK_product_variant_price_non_negative" CHECK (price >= 0),
    CONSTRAINT fk_product_variants_products_product_id FOREIGN KEY (product_id) REFERENCES products (id) ON DELETE RESTRICT
);

CREATE TABLE availability_exceptions (
    id uuid NOT NULL,
    service_id uuid NOT NULL,
    exception_date date NOT NULL,
    is_blocked boolean NOT NULL,
    start_time time without time zone,
    end_time time without time zone,
    note character varying(250),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_availability_exceptions PRIMARY KEY (id),
    CONSTRAINT fk_availability_exceptions_services_service_id FOREIGN KEY (service_id) REFERENCES services (id) ON DELETE RESTRICT
);

CREATE TABLE availability_rules (
    id uuid NOT NULL,
    service_id uuid NOT NULL,
    day_of_week integer NOT NULL,
    start_time time without time zone NOT NULL,
    end_time time without time zone NOT NULL,
    is_active boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_availability_rules PRIMARY KEY (id),
    CONSTRAINT fk_availability_rules_services_service_id FOREIGN KEY (service_id) REFERENCES services (id) ON DELETE RESTRICT
);

CREATE TABLE service_translations (
    id uuid NOT NULL,
    service_id uuid NOT NULL,
    locale character varying(10) NOT NULL,
    name character varying(200) NOT NULL,
    description text,
    meta_title character varying(300),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_service_translations PRIMARY KEY (id),
    CONSTRAINT fk_service_translations_services_service_id FOREIGN KEY (service_id) REFERENCES services (id) ON DELETE RESTRICT
);

CREATE TABLE sessions (
    id uuid NOT NULL,
    service_id uuid NOT NULL,
    location_id uuid,
    starts_at timestamp with time zone NOT NULL,
    ends_at timestamp with time zone NOT NULL,
    capacity integer NOT NULL,
    booked_count integer NOT NULL,
    is_active boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_sessions PRIMARY KEY (id),
    CONSTRAINT "CK_session_booked_count_non_negative" CHECK (booked_count >= 0),
    CONSTRAINT "CK_session_booked_count_within_capacity" CHECK (booked_count <= capacity),
    CONSTRAINT "CK_session_capacity_positive" CHECK (capacity > 0),
    CONSTRAINT "CK_session_starts_before_ends" CHECK (starts_at < ends_at),
    CONSTRAINT fk_sessions_locations_location_id FOREIGN KEY (location_id) REFERENCES locations (id) ON DELETE RESTRICT,
    CONSTRAINT fk_sessions_services_service_id FOREIGN KEY (service_id) REFERENCES services (id) ON DELETE RESTRICT
);

CREATE TABLE product_images (
    id uuid NOT NULL,
    product_id uuid NOT NULL,
    product_variant_id uuid,
    storage_key character varying(500) NOT NULL,
    alt_text_tr character varying(300),
    alt_text_en character varying(300),
    sort_order integer NOT NULL,
    is_primary boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_product_images PRIMARY KEY (id),
    CONSTRAINT fk_product_images_product_variants_product_variant_id FOREIGN KEY (product_variant_id) REFERENCES product_variants (id) ON DELETE RESTRICT,
    CONSTRAINT fk_product_images_products_product_id FOREIGN KEY (product_id) REFERENCES products (id) ON DELETE RESTRICT
);

CREATE TABLE bookings (
    id uuid NOT NULL,
    session_id uuid NOT NULL,
    user_id uuid,
    payment_id uuid,
    contact_name character varying(150) NOT NULL,
    contact_email character varying(256) NOT NULL,
    contact_phone character varying(30) NOT NULL,
    price_snapshot numeric(12,2) NOT NULL,
    deposit_amount_snapshot numeric(12,2),
    currency character varying(3) NOT NULL,
    payment_mode_snapshot character varying(50) NOT NULL,
    party_size integer NOT NULL,
    status character varying(50) NOT NULL,
    deposit_paid boolean NOT NULL,
    notes character varying(500),
    expires_at timestamp with time zone,
    cancelled_at timestamp with time zone,
    cancellation_reason character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_bookings PRIMARY KEY (id),
    CONSTRAINT "CK_booking_deposit_snapshot_non_negative" CHECK (deposit_amount_snapshot IS NULL OR deposit_amount_snapshot >= 0),
    CONSTRAINT "CK_booking_party_size_positive" CHECK (party_size > 0),
    CONSTRAINT "CK_booking_price_snapshot_non_negative" CHECK (price_snapshot >= 0),
    CONSTRAINT fk_bookings_sessions_session_id FOREIGN KEY (session_id) REFERENCES sessions (id) ON DELETE RESTRICT
);

CREATE INDEX ix_addresses_user_id ON addresses (user_id);

CREATE INDEX ix_audit_logs_actor_id ON audit_logs (actor_id);

CREATE INDEX ix_audit_logs_created_at ON audit_logs (created_at);

CREATE INDEX ix_audit_logs_entity_type_entity_id ON audit_logs (entity_type, entity_id);

CREATE INDEX ix_availability_exceptions_service_id ON availability_exceptions (service_id);

CREATE INDEX ix_availability_rules_service_id ON availability_rules (service_id);

CREATE INDEX ix_back_in_stock_subscriptions_product_id_is_notified ON back_in_stock_subscriptions (product_id, is_notified);

CREATE UNIQUE INDEX ix_back_in_stock_subscriptions_product_id_product_variant_id_g ON back_in_stock_subscriptions (product_id, product_variant_id, guest_email) WHERE guest_email IS NOT NULL;

CREATE UNIQUE INDEX ix_back_in_stock_subscriptions_product_id_product_variant_id_u ON back_in_stock_subscriptions (product_id, product_variant_id, user_id) WHERE user_id IS NOT NULL;

CREATE INDEX ix_blog_post_translations_blog_post_id ON blog_post_translations (blog_post_id);

CREATE UNIQUE INDEX ix_blog_post_translations_locale_slug ON blog_post_translations (locale, slug);

CREATE INDEX ix_blog_posts_is_published_published_at ON blog_posts (is_published, published_at);

CREATE INDEX ix_bookings_expires_at ON bookings (expires_at) WHERE status = 'PendingPayment';

CREATE INDEX ix_bookings_session_id_status ON bookings (session_id, status);

CREATE INDEX ix_bookings_user_id_status ON bookings (user_id, status);

CREATE INDEX ix_cart_items_cart_id ON cart_items (cart_id);

CREATE INDEX ix_carts_expires_at ON carts (expires_at);

CREATE INDEX ix_carts_guest_token ON carts (guest_token);

CREATE INDEX ix_carts_user_id ON carts (user_id);

CREATE INDEX ix_categories_parent_category_id ON categories (parent_category_id);

CREATE INDEX ix_category_translations_category_id ON category_translations (category_id);

CREATE UNIQUE INDEX ix_category_translations_locale_slug ON category_translations (locale, slug);

CREATE INDEX ix_collection_products_product_id ON collection_products (product_id);

CREATE INDEX ix_collection_translations_collection_id ON collection_translations (collection_id);

CREATE UNIQUE INDEX ix_collections_slug ON collections (slug);

CREATE INDEX ix_consent_records_user_id_consent_type ON consent_records (user_id, consent_type);

CREATE INDEX ix_custom_order_attachments_custom_order_request_id ON custom_order_attachments (custom_order_request_id);

CREATE INDEX ix_custom_order_quotes_custom_order_request_id ON custom_order_quotes (custom_order_request_id);

CREATE UNIQUE INDEX ix_custom_order_quotes_quote_number ON custom_order_quotes (quote_number);

CREATE INDEX ix_custom_order_requests_status ON custom_order_requests (status);

CREATE INDEX ix_custom_order_requests_user_id ON custom_order_requests (user_id);

CREATE INDEX ix_custom_order_status_histories_custom_order_request_id ON custom_order_status_histories (custom_order_request_id);

CREATE UNIQUE INDEX ix_discount_codes_code ON discount_codes (code);

CREATE INDEX ix_discount_redemptions_discount_code_id ON discount_redemptions (discount_code_id);

CREATE INDEX ix_email_outboxes_status_scheduled_at ON email_outboxes (status, scheduled_at);

CREATE INDEX ix_favorites_user_id ON favorites (user_id);

CREATE UNIQUE INDEX ix_favorites_user_id_product_id ON favorites (user_id, product_id);

CREATE INDEX ix_gallery_item_translations_gallery_item_id ON gallery_item_translations (gallery_item_id);

CREATE INDEX ix_gift_card_transactions_gift_card_id ON gift_card_transactions (gift_card_id);

CREATE UNIQUE INDEX ix_gift_cards_code_hash ON gift_cards (code_hash);

CREATE INDEX ix_gift_cards_issued_to_user_id ON gift_cards (issued_to_user_id);

CREATE INDEX ix_gift_cards_order_id ON gift_cards (order_id);

CREATE INDEX ix_order_items_order_id ON order_items (order_id);

CREATE INDEX ix_order_status_histories_order_id ON order_status_histories (order_id);

CREATE INDEX ix_orders_created_at ON orders (created_at);

CREATE UNIQUE INDEX ix_orders_order_number ON orders (order_number);

CREATE INDEX ix_orders_status ON orders (status);

CREATE INDEX ix_orders_user_id ON orders (user_id);

CREATE INDEX ix_page_translations_page_id ON page_translations (page_id);

CREATE UNIQUE INDEX ix_pages_slug ON pages (slug);

CREATE INDEX ix_payment_events_payment_id ON payment_events (payment_id);

CREATE UNIQUE INDEX ix_payment_refunds_iyzico_refund_reference ON payment_refunds (iyzico_refund_reference) WHERE iyzico_refund_reference IS NOT NULL;

CREATE INDEX ix_payment_refunds_payment_id ON payment_refunds (payment_id);

CREATE INDEX ix_payments_booking_id ON payments (booking_id);

CREATE UNIQUE INDEX ix_payments_conversation_id ON payments (conversation_id);

CREATE UNIQUE INDEX ix_payments_iyzico_payment_id ON payments (iyzico_payment_id) WHERE iyzico_payment_id IS NOT NULL;

CREATE INDEX ix_payments_order_id ON payments (order_id);

CREATE INDEX ix_payments_status ON payments (status);

CREATE INDEX ix_product_images_product_id_is_primary ON product_images (product_id, is_primary);

CREATE INDEX ix_product_images_product_variant_id ON product_images (product_variant_id);

CREATE INDEX ix_product_tags_tag_id ON product_tags (tag_id);

CREATE UNIQUE INDEX ix_product_translations_locale_slug ON product_translations (locale, slug);

CREATE INDEX ix_product_translations_product_id ON product_translations (product_id);

CREATE INDEX ix_product_variants_product_id_is_active ON product_variants (product_id, is_active);

CREATE UNIQUE INDEX ix_product_variants_sku ON product_variants (sku);

CREATE INDEX ix_products_category_id_is_deleted_is_active ON products (category_id, is_deleted, is_active);

CREATE INDEX ix_products_product_type_is_active ON products (product_type, is_active);

CREATE INDEX ix_review_images_review_id ON review_images (review_id);

CREATE INDEX ix_reviews_product_id_status ON reviews (product_id, status);

CREATE UNIQUE INDEX ix_reviews_user_id_product_id ON reviews (user_id, product_id);

CREATE INDEX ix_role_claims_role_id ON role_claims (role_id);

CREATE UNIQUE INDEX "RoleNameIndex" ON roles (normalized_name);

CREATE INDEX ix_service_translations_service_id ON service_translations (service_id);

CREATE INDEX ix_services_location_id ON services (location_id);

CREATE INDEX ix_sessions_location_id ON sessions (location_id);

CREATE INDEX ix_sessions_service_id_starts_at ON sessions (service_id, starts_at);

CREATE INDEX ix_sessions_starts_at_ends_at ON sessions (starts_at, ends_at);

CREATE INDEX ix_shipments_order_id ON shipments (order_id);

CREATE UNIQUE INDEX ix_site_settings_key ON site_settings (key);

CREATE UNIQUE INDEX ix_stock_items_product_id ON stock_items (product_id) WHERE product_variant_id IS NULL;

CREATE UNIQUE INDEX ix_stock_items_product_variant_id ON stock_items (product_variant_id) WHERE product_variant_id IS NOT NULL;

CREATE INDEX ix_stock_movements_stock_item_id ON stock_movements (stock_item_id);

CREATE INDEX ix_stock_reservations_cart_id ON stock_reservations (cart_id);

CREATE UNIQUE INDEX ix_stock_reservations_exclusive ON stock_reservations (stock_item_id) WHERE status = 'Active' AND is_exclusive = true;

CREATE INDEX ix_stock_reservations_status_expires_at ON stock_reservations (status, expires_at);

CREATE UNIQUE INDEX ix_tags_name ON tags (name);

CREATE UNIQUE INDEX ix_tags_slug ON tags (slug);

CREATE INDEX ix_user_claims_user_id ON user_claims (user_id);

CREATE INDEX ix_user_logins_user_id ON user_logins (user_id);

CREATE INDEX ix_user_roles_role_id ON user_roles (role_id);

CREATE INDEX "EmailIndex" ON users (normalized_email);

CREATE UNIQUE INDEX "UserNameIndex" ON users (normalized_user_name);


                ALTER TABLE sessions ADD CONSTRAINT session_no_overlap 
                EXCLUDE USING gist (
                    location_id WITH =,
                    tstzrange(starts_at, ends_at, '[)') WITH &&
                ) WHERE (is_active = true AND location_id IS NOT NULL);
            


                CREATE UNIQUE INDEX ix_discount_codes_code_upper 
                ON discount_codes (upper(code));
            

INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
VALUES ('20261107202400_InitialCreate', '10.0.14');

COMMIT;


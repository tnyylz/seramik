-- Kullanıcı oluştur (henüz yoksa)
DO $$
BEGIN
  IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'seramik_app') THEN
    CREATE USER seramik_app WITH PASSWORD 'seyma';
  END IF;
END
$$;

-- Veritabanı oluştur (henüz yoksa) 
SELECT 'CREATE DATABASE seramik_dev OWNER seramik_app ENCODING ''UTF8'' TEMPLATE template0'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'seramik_dev')\gexec

-- Yetki ver
GRANT ALL PRIVILEGES ON DATABASE seramik_dev TO seramik_app;

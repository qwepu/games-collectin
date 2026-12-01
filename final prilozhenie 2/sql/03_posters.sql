-- Колонка для постеров (картинки хранятся прямо в БД). Приложение создаёт её само при входе,
-- но можно выполнить и вручную в pgAdmin:
ALTER TABLE public.games ADD COLUMN IF NOT EXISTS poster bytea;

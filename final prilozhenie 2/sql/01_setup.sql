-- Выполнить в pgAdmin: ПКМ по MyDataBase -> Query Tool -> вставить -> F5.
-- Скрипт безопасный: ничего не удаляет и не трогает уже существующие данные.
-- Таблицы games, genres, platforms, roles у вас уже есть (по присланным DDL).

CREATE EXTENSION IF NOT EXISTS pgcrypto;   -- bcrypt-хеширование паролей

-- Домены (создаются только если их ещё нет)
DO $$ BEGIN CREATE DOMAIN public.login_domain AS varchar(30) CHECK (VALUE ~ '^[A-Za-z0-9_]{3,30}$');
EXCEPTION WHEN duplicate_object THEN NULL; END $$;
DO $$ BEGIN CREATE DOMAIN public.game_title_domain AS varchar(100) CHECK (length(trim(VALUE)) > 0);
EXCEPTION WHEN duplicate_object THEN NULL; END $$;
DO $$ BEGIN CREATE DOMAIN public.rating_domain AS smallint CHECK (VALUE BETWEEN 1 AND 10);
EXCEPTION WHEN duplicate_object THEN NULL; END $$;
DO $$ BEGIN CREATE DOMAIN public.game_status_domain AS varchar(20) CHECK (VALUE IN ('planned','playing','completed','dropped'));
EXCEPTION WHEN duplicate_object THEN NULL; END $$;
DO $$ BEGIN CREATE DOMAIN public.user_role_domain AS varchar(20) CHECK (VALUE IN ('admin','manager','user'));
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

-- Роли
INSERT INTO public.roles(name) VALUES ('admin'),('manager'),('user') ON CONFLICT (name) DO NOTHING;

-- Таблицы, которых не было в присланных файлах (создадутся, только если отсутствуют)
CREATE TABLE IF NOT EXISTS public.users (
    id            serial PRIMARY KEY,
    login         public.login_domain NOT NULL UNIQUE,
    password_hash text NOT NULL,
    role_id       integer NOT NULL REFERENCES public.roles(id),
    created_at    timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE IF NOT EXISTS public.user_games (
    id       serial PRIMARY KEY,
    user_id  integer NOT NULL REFERENCES public.users(id) ON DELETE CASCADE,
    game_id  integer NOT NULL REFERENCES public.games(id) ON DELETE CASCADE,
    status   public.game_status_domain NOT NULL DEFAULT 'planned',
    rating   public.rating_domain,
    added_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (user_id, game_id)
);

CREATE TABLE IF NOT EXISTS public.game_suggestions (
    id           serial PRIMARY KEY,
    user_id      integer NOT NULL REFERENCES public.users(id) ON DELETE CASCADE,
    title        public.game_title_domain NOT NULL,
    genre_id     integer NOT NULL REFERENCES public.genres(id),
    platform_id  integer NOT NULL REFERENCES public.platforms(id),
    release_year integer CHECK (release_year BETWEEN 1950 AND 2100),
    description  text DEFAULT '',
    status       varchar(20) NOT NULL DEFAULT 'new' CHECK (status IN ('new','accepted','rejected','received')),
    game_id      integer REFERENCES public.games(id) ON DELETE SET NULL,
    manager_id   integer REFERENCES public.users(id) ON DELETE SET NULL,
    created_at   timestamptz NOT NULL DEFAULT now()
);

-- Если users / user_games / game_suggestions уже существовали с другим набором столбцов,
-- добавим недостающие необязательные (не трогая существующие):
ALTER TABLE public.users            ADD COLUMN IF NOT EXISTS created_at timestamptz NOT NULL DEFAULT now();
ALTER TABLE public.user_games       ADD COLUMN IF NOT EXISTS added_at   timestamptz NOT NULL DEFAULT now();
ALTER TABLE public.game_suggestions ADD COLUMN IF NOT EXISTS game_id    integer REFERENCES public.games(id) ON DELETE SET NULL;
ALTER TABLE public.game_suggestions ADD COLUMN IF NOT EXISTS manager_id integer REFERENCES public.users(id) ON DELETE SET NULL;
ALTER TABLE public.game_suggestions ADD COLUMN IF NOT EXISTS created_at timestamptz NOT NULL DEFAULT now();

-- Жанры / платформы заполняем, только если таблицы пустые
INSERT INTO public.genres(name)
SELECT v FROM (VALUES ('Action'),('RPG'),('Strategy'),('Adventure'),('Simulator'),('Sports'),('Racing'),('Horror')) t(v)
WHERE NOT EXISTS (SELECT 1 FROM public.genres);
INSERT INTO public.platforms(name)
SELECT v FROM (VALUES ('PC'),('PlayStation'),('Xbox'),('Nintendo Switch'),('Mobile'),('VR')) t(v)
WHERE NOT EXISTS (SELECT 1 FROM public.platforms);

-- Тестовые учётные записи (если ещё нет): admin/Admin123, manager/Manager123, user/User12345
INSERT INTO public.users(login, password_hash, role_id)
SELECT 'admin', crypt('Admin123', gen_salt('bf')), (SELECT id FROM public.roles WHERE name='admin')
WHERE NOT EXISTS (SELECT 1 FROM public.users WHERE login='admin');
INSERT INTO public.users(login, password_hash, role_id)
SELECT 'manager', crypt('Manager123', gen_salt('bf')), (SELECT id FROM public.roles WHERE name='manager')
WHERE NOT EXISTS (SELECT 1 FROM public.users WHERE login='manager');
INSERT INTO public.users(login, password_hash, role_id)
SELECT 'user', crypt('User12345', gen_salt('bf')), (SELECT id FROM public.roles WHERE name='user')
WHERE NOT EXISTS (SELECT 1 FROM public.users WHERE login='user');

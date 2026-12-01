-- ОПЦИОНАЛЬНО: добить основные таблицы до 100+ записей (повторный запуск ничего не дублирует).

-- 120 игр
WITH g AS (SELECT array_agg(id ORDER BY id) a FROM public.genres),
     p AS (SELECT array_agg(id ORDER BY id) a FROM public.platforms)
INSERT INTO public.games(title, genre_id, platform_id, release_year, description)
SELECT 'Game '||i, g.a[1 + i % cardinality(g.a)], p.a[1 + i % cardinality(p.a)], 2000 + i % 25, 'Описание игры №'||i
FROM generate_series(1,120) i, g, p
WHERE NOT EXISTS (SELECT 1 FROM public.games x WHERE x.title = 'Game '||i);

-- 100 пользователей player1..player100 (пароль Pass1234)
INSERT INTO public.users(login, password_hash, role_id)
SELECT 'player'||i, crypt('Pass1234', gen_salt('bf', 4)), (SELECT id FROM public.roles WHERE name='user')
FROM generate_series(1,100) i
WHERE NOT EXISTS (SELECT 1 FROM public.users WHERE login = 'player'||i);

-- по 2 случайные игры в коллекции каждого player
INSERT INTO public.user_games(user_id, game_id, status, rating)
SELECT u.id, g.id,
       (ARRAY['planned','playing','completed','dropped'])[1 + floor(random()*4)::int],
       1 + floor(random()*10)::int
FROM public.users u
CROSS JOIN LATERAL (SELECT id FROM public.games ORDER BY random() LIMIT 2) g
WHERE u.login LIKE 'player%'
ON CONFLICT (user_id, game_id) DO NOTHING;

-- по одному предложению от каждого player
INSERT INTO public.game_suggestions(user_id, title, genre_id, platform_id, release_year, description)
SELECT u.id, 'Suggested game '||u.id, (SELECT min(id) FROM public.genres), (SELECT min(id) FROM public.platforms), 2020, 'Предложено пользователем'
FROM public.users u
WHERE u.login LIKE 'player%'
  AND NOT EXISTS (SELECT 1 FROM public.game_suggestions s WHERE s.user_id = u.id);

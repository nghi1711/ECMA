-- Apply after migrations + initial Admin seed on a NEW disposable database only.
DO $$
BEGIN
    IF current_database() !~* '(dev|test)' OR EXISTS (SELECT 1 FROM events) THEN
        RAISE EXCEPTION 'Requires an empty disposable dev/test database';
    END IF;
END $$;
INSERT INTO users (id, username, password_hash, security_stamp, full_name, role, status, created_at)
SELECT gen_random_uuid(), 'perfuser' || n, 'unusable-test-hash', gen_random_uuid()::text, 'Performance attendee ' || n, 0, 0, now()
FROM generate_series(1, 10) n;
INSERT INTO events (id, owner_id, type, title, description, location, start_at, end_at, capacity, status, created_at, is_deleted)
SELECT gen_random_uuid(), (SELECT id FROM users WHERE role = 2 LIMIT 1), 0,
       'Performance event ' || n, 'NFR-05 fixture', 'Test venue',
       date_trunc('minute', now()) + interval '1 day', date_trunc('minute', now()) + interval '1 day 2 hours', 100, 1, now(), false
FROM generate_series(1, 1000) n;
INSERT INTO registrations (id, event_id, user_id, code, status, registered_at)
SELECT gen_random_uuid(), e.id, u.id, 'REG-' || lpad(upper(to_hex(row_number() OVER ())), 12, '0'), 0, now()
FROM events e CROSS JOIN users u WHERE u.username LIKE 'perfuser%';
SELECT (SELECT count(*) FROM events) AS events, (SELECT count(*) FROM registrations) AS registrations;

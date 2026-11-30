-- XPBRO_DATABASE_SCHEMA.sql
-- Version: 1.0
-- Target: Supabase PostgreSQL
-- Idempotent

create extension if not exists pgcrypto;
create extension if not exists citext;

create schema if not exists xpbro;

create or replace function xpbro.update_updated_at_column()
returns trigger
language plpgsql
as $$
begin
    new.updated_at = now();
    return new;
end;
$$;

create table if not exists xpbro.users
(
    id uuid primary key default gen_random_uuid(),
    email citext not null unique,
    password_hash text,
    google_id varchar(255),
    first_name varchar(100) not null,
    last_name varchar(100) not null,
    email_confirmed boolean not null default false,
    is_active boolean not null default true,
    last_read_news_id bigint,
    created_at timestamptz not null default now(),
    updated_at timestamptz not null default now()
);

drop trigger if exists trg_users_updated_at on xpbro.users;
create trigger trg_users_updated_at
before update on xpbro.users
for each row execute function xpbro.update_updated_at_column();

create table if not exists xpbro.roles
(
    id serial primary key,
    name varchar(50) not null unique,
    description varchar(255),
    created_at timestamptz not null default now()
);

create table if not exists xpbro.user_roles
(
    user_id uuid not null references xpbro.users(id) on delete cascade,
    role_id integer not null references xpbro.roles(id) on delete cascade,
    assigned_at timestamptz not null default now(),
    primary key(user_id, role_id)
);

create table if not exists xpbro.refresh_tokens
(
    id uuid primary key default gen_random_uuid(),
    user_id uuid not null references xpbro.users(id) on delete cascade,
    token text not null unique,
    expires_at timestamptz not null,
    created_at timestamptz not null default now(),
    revoked_at timestamptz,
    replaced_by_token text
);

create table if not exists xpbro.email_verification_tokens
(
    id uuid primary key default gen_random_uuid(),
    user_id uuid not null references xpbro.users(id) on delete cascade,
    token uuid not null unique default gen_random_uuid(),
    created_at timestamptz not null default now(),
    expires_at timestamptz not null,
    used_at timestamptz
);

create table if not exists xpbro.password_reset_tokens
(
    id uuid primary key default gen_random_uuid(),
    user_id uuid not null references xpbro.users(id) on delete cascade,
    token uuid not null unique default gen_random_uuid(),
    created_at timestamptz not null default now(),
    expires_at timestamptz not null,
    used_at timestamptz
);

create table if not exists xpbro.user_sessions
(
    id uuid primary key default gen_random_uuid(),
    user_id uuid not null references xpbro.users(id) on delete cascade,
    refresh_token_id uuid references xpbro.refresh_tokens(id) on delete set null,
    ip_address varchar(100),
    user_agent text,
    created_at timestamptz not null default now(),
    last_seen_at timestamptz not null default now(),
    revoked_at timestamptz
);

create table if not exists xpbro.audit_logs
(
    id bigint generated always as identity primary key,
    user_id uuid references xpbro.users(id) on delete set null,
    action varchar(100) not null,
    entity varchar(100) not null,
    entity_id varchar(100) not null,
    details jsonb,
    created_at timestamptz not null default now()
);

create index if not exists ix_users_email on xpbro.users(email);
create index if not exists ix_refresh_tokens_user on xpbro.refresh_tokens(user_id);
create index if not exists ix_refresh_tokens_token on xpbro.refresh_tokens(token);
create index if not exists ix_user_roles_user on xpbro.user_roles(user_id);
create index if not exists ix_user_roles_role on xpbro.user_roles(role_id);
create index if not exists ix_email_verification_token on xpbro.email_verification_tokens(token);
create index if not exists ix_email_verification_user on xpbro.email_verification_tokens(user_id);
create index if not exists ix_password_reset_token on xpbro.password_reset_tokens(token);
create index if not exists ix_password_reset_user on xpbro.password_reset_tokens(user_id);
create index if not exists ix_sessions_user on xpbro.user_sessions(user_id);
create index if not exists ix_audit_user on xpbro.audit_logs(user_id);

create table if not exists xpbro.news_posts
(
    id bigint generated always as identity primary key,
    slug varchar(200) not null unique,
    title varchar(300) not null,
    excerpt varchar(1000) not null,
    body_html text not null,
    cover_image_url varchar(1000),
    type varchar(30) not null check (type in ('announcement', 'release', 'maintenance')),
    is_pinned boolean not null default false,
    is_published boolean not null default false,
    published_at timestamptz,
    created_at timestamptz not null default now(),
    updated_at timestamptz not null default now(),
    constraint news_posts_published_at_check check (not is_published or published_at is not null)
);

create index if not exists ix_news_posts_public_order
    on xpbro.news_posts (is_published, is_pinned desc, published_at desc, id desc);

insert into xpbro.roles(name, description)
values
('Admin','System administrator'),
('Manager','Business manager'),
('User','Standard application user')
on conflict(name) do nothing;

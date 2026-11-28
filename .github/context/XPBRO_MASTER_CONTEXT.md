# XPBRO_MASTER_CONTEXT

## Project Overview

Backend:
- .NET 10
- ASP.NET Core 10
- Npgsql
- ADO.NET pur
- JWT
- Google OAuth
- RBAC
- PostgreSQL (Supabase)

Frontend:
- React 19
- TypeScript
- Vite
- TanStack Query
- React Router
- Axios

Nu folosim:
- Entity Framework
- Dapper
- Supabase Auth
- ASP.NET Identity

## Architecture

React -> ASP.NET Core API -> Supabase PostgreSQL

ASP.NET gestioneaza complet autentificarea.
Supabase este folosit doar ca PostgreSQL administrat.

## Database Schema

Schema: xpbro

Extensii:
- pgcrypto
- citext

### users
- id uuid primary key
- email citext unique not null
- password_hash text
- google_id varchar(255)
- first_name varchar(100)
- last_name varchar(100)
- email_confirmed boolean
- is_active boolean
- created_at timestamptz
- updated_at timestamptz

### roles
- id serial primary key
- name varchar(50) unique
- description varchar(255)
- created_at timestamptz

Seed roles:
- Admin
- Manager
- User

### user_roles
- user_id uuid
- role_id int
- assigned_at timestamptz
- primary key(user_id, role_id)

### refresh_tokens
- id uuid primary key
- user_id uuid
- token text unique
- expires_at timestamptz
- created_at timestamptz
- revoked_at timestamptz
- replaced_by_token text

### email_verification_tokens
- id uuid primary key
- user_id uuid
- token uuid unique
- created_at timestamptz
- expires_at timestamptz
- used_at timestamptz

### password_reset_tokens
- id uuid primary key
- user_id uuid
- token uuid unique
- created_at timestamptz
- expires_at timestamptz
- used_at timestamptz

### user_sessions
- id uuid primary key
- user_id uuid
- refresh_token_id uuid
- ip_address varchar(100)
- user_agent text
- created_at timestamptz
- last_seen_at timestamptz
- revoked_at timestamptz

### audit_logs
- id bigint identity primary key
- user_id uuid
- action varchar(100)
- entity varchar(100)
- entity_id varchar(100)
- details jsonb
- created_at timestamptz

## Authentication Rules

Access Token:
- JWT
- 15 minute

Refresh Token:
- 30 zile
- HttpOnly Cookie
- Secure=true
- SameSite=None

Login blocat daca:
- EmailConfirmed = false
- IsActive = false

Google OAuth:
- creare automata utilizator
- EmailConfirmed = true
- rol implicit User

## Repositories Implemented

### UserRepository
- GetById
- GetByEmail
- GetAll
- Create
- Update
- UpdateEmail
- UpdatePassword
- ConfirmEmail
- Enable
- Disable
- Delete
- AnyAdminsExist

### RoleRepository
- GetRoles
- GetRolesForUsers
- HasRole
- AssignRole
- RemoveRole
- GetAllRoles
- CountUsersInRole

### TokenRepository
- Save
- Get
- Revoke
- Replace
- RevokeAll
- DeleteExpired

## Controllers

### AuthController
- POST /api/auth/register
- POST /api/auth/login
- POST /api/auth/refresh
- POST /api/auth/logout
- POST /api/auth/logout-all
- GET /api/auth/google/login
- GET /api/auth/google/callback

Planned:
- GET /api/auth/verify-email
- POST /api/auth/forgot-password
- POST /api/auth/reset-password

### AccountController
- GET /api/account/me
- PUT /api/account/profile
- PUT /api/account/change-password

Planned:
- GET /api/account/sessions
- DELETE /api/account/sessions/{id}

### UsersController (Admin only)
- GET /api/users
- GET /api/users/{id}
- PUT /api/users/{id}
- PUT /api/users/{id}/enable
- PUT /api/users/{id}/disable
- GET /api/users/{id}/roles
- POST /api/users/{id}/roles
- DELETE /api/users/{id}/roles/{role}
- PUT /api/users/{id}/reset-password
- DELETE /api/users/{id}

## Admin Rules

Admin poate:
- Enable User
- Disable User
- Delete User
- Edit User
- Reset Password
- Assign Roles
- Remove Roles

Restrictii:
- Nu poate sterge ultimul Admin
- Nu se poate sterge pe sine

## Seeder

IAdminSeeder + AdminSeeder

La startup:
- verifica AnyAdminsExist()
- daca nu exista niciun Admin:
  - creeaza admin@xpbro.com
  - parola Admin123!
  - EmailConfirmed=true
  - IsActive=true
  - atribuie rol Admin

## Program.cs

Configurat pentru:
- JWT
- Google OAuth
- Swagger
- CORS
- Repository DI
- Services DI
- Admin Seeder

CORS:
- http://localhost:5173
- https://app.xpbro.com

## Future Work

Backend:
- SessionRepository
- EmailVerificationRepository
- PasswordResetRepository
- EmailService
- VerifyEmail
- ForgotPassword
- ResetPassword

Frontend:
- AuthContext
- Axios Client
- TanStack Query
- Login
- Register
- Google Callback
- ProtectedRoute
- AdminRoute
- Users Page
- Admin Panel

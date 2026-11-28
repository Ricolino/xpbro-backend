# XPBRO_BACKEND_IMPLEMENTATION

## Scope
Acest document contine sumarul implementarii backend-ului XPBRO generata pana acum.

## Namespace

```csharp
namespace XpBro.Api;
```

## Technology Stack

- .NET 10
- ASP.NET Core 10
- PostgreSQL (Supabase)
- Npgsql
- ADO.NET pur
- JWT
- Google OAuth
- RBAC
- HttpOnly Refresh Cookies

## Program.cs

Servicii configurate:
- Controllers
- Swagger
- CORS
- JWT Authentication
- Google Authentication
- Authorization
- UserRepository
- RoleRepository
- TokenRepository
- PasswordService
- JwtService
- RefreshTokenService
- CurrentUserService
- AdminSeeder

## Models

### User

```csharp
Id
Email
PasswordHash
GoogleId
FirstName
LastName
EmailConfirmed
IsActive
```

### RefreshToken

```csharp
Id
UserId
Token
ExpiresAt
RevokedAt
ReplacedByToken
```

## Repository Layer

### UserRepository

Implemented:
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

Database:

```sql
xpbro.users
```

### RoleRepository

Implemented:
- GetRoles
- GetRolesForUsers
- HasRole
- AssignRole
- RemoveRole
- GetAllRoles
- CountUsersInRole

Database:

```sql
xpbro.roles
xpbro.user_roles
```

Optimization:

```text
GetRolesForUsers()
```

elimina problema N+1 queries.

### TokenRepository

Implemented:
- Save
- Get
- Revoke
- Replace
- RevokeAll
- DeleteExpired

Database:

```sql
xpbro.refresh_tokens
```

## Services

### PasswordService

Foloseste:

```text
BCrypt.Net
```

Methods:
- Hash
- Verify

### JwtService

Genereaza JWT cu:

Claims:
- sub
- email
- role

### RefreshTokenService

Genereaza:

```text
64-byte cryptographically secure token
```

### CurrentUserService

Methods:
- UserId()
- Email()
- IsAuthenticated()

## AuthController

Route:

```text
/api/auth
```

Endpoints:

### Register

```http
POST /api/auth/register
```

Flow:
- Check email exists
- Hash password
- Create user
- Assign User role

### Login

```http
POST /api/auth/login
```

Flow:
- Verify user exists
- Verify active
- Verify email confirmed
- Verify password
- Load roles
- Generate JWT
- Generate Refresh Token
- Save Refresh Token
- Return Access Token
- Set HttpOnly Cookie

### Refresh

```http
POST /api/auth/refresh
```

Flow:
- Read refresh cookie
- Validate token
- Rotate token
- Generate new JWT

### Logout

```http
POST /api/auth/logout
```

Flow:
- Revoke refresh token
- Delete cookie

### Logout All

```http
POST /api/auth/logout-all
```

Flow:
- RevokeAll(userId)
- Delete cookie

### Google Login

```http
GET /api/auth/google/login
```

### Google Callback

```http
GET /api/auth/google/callback
```

Flow:
- Read Google claims
- Create user if missing
- Assign User role
- Generate JWT
- Generate Refresh Token
- Redirect frontend

## AccountController

Route:

```text
/api/account
```

Authorization:

```csharp
[Authorize]
```

Endpoints:

### GET /me

Returns:
- user profile
- roles

### PUT /profile

Updates:
- FirstName
- LastName

### PUT /change-password

Flow:
- Verify old password
- Hash new password
- Save

Planned:
- sessions management

## UsersController

Authorization:

```csharp
[Authorize(Roles = "Admin")]
```

Endpoints:
- GET users
- GET user
- PUT user
- ENABLE user
- DISABLE user
- DELETE user
- GET roles
- ASSIGN role
- REMOVE role
- RESET password

Rules:
- Cannot delete self
- Cannot delete last admin

## AdminSeeder

Startup execution.

Flow:
- Check AnyAdminsExist()
- If false:
  - create admin@xpbro.com
  - password Admin123!
  - email confirmed
  - active
  - assign Admin role

## Authentication Rules

Login requires:

```text
EmailConfirmed = true
IsActive = true
```

## Refresh Cookie

```csharp
HttpOnly = true
Secure = true
SameSite = None
```

Frontend cannot access refresh token.

## Planned Repositories

- SessionRepository
- EmailVerificationRepository
- PasswordResetRepository

## Planned Features

- Verify Email
- Forgot Password
- Reset Password
- Session Management
- Active Devices
- Audit Logging Integration


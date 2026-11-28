# XPBRO_API_CONTRACT

## Base URL

Development:

```text
https://localhost:5001/api
```

Production:

```text
https://api.xpbro.com/api
```

---

# Authentication

## Access Token

Returned in response body.

```json
{
  "accessToken": "jwt-token"
}
```

## Refresh Token

Returned as:

```text
HttpOnly Cookie
```

Frontend never reads refresh token.

---

# AUTH CONTROLLER

Route:

```text
/api/auth
```

## Register

POST /auth/register

Request

```json
{
  "email": "user@example.com",
  "password": "Password123!",
  "firstName": "John",
  "lastName": "Doe"
}
```

Responses:

```text
200 OK
400 BadRequest
```

---

## Login

POST /auth/login

Request

```json
{
  "email": "user@example.com",
  "password": "Password123!"
}
```

Response

```json
{
  "accessToken": "jwt-token"
}
```

Status:

```text
200 OK
401 Unauthorized
```

---

## Refresh

POST /auth/refresh

Request:

```text
(no body)
```

Uses refreshToken cookie.

Response

```json
{
  "accessToken": "jwt-token"
}
```

---

## Logout

POST /auth/logout

Request:

```text
(no body)
```

Response:

```text
200 OK
```

---

## Logout All

POST /auth/logout-all

Authorization:

```text
Bearer Token
```

Response:

```text
200 OK
```

---

## Google Login

GET /auth/google/login

Redirects to Google OAuth.

---

## Google Callback

GET /auth/google/callback

Response:

```text
302 Redirect
```

Redirect:

```text
/frontend/auth/callback?token=jwt
```

---

## Verify Email (planned)

GET /auth/verify-email?token={token}

---

## Forgot Password (planned)

POST /auth/forgot-password

```json
{
  "email": "user@example.com"
}
```

---

## Reset Password (planned)

POST /auth/reset-password

```json
{
  "token": "guid",
  "password": "Password123!"
}
```

---

# ACCOUNT CONTROLLER

Route:

```text
/api/account
```

Requires Authorization header.

---

## Me

GET /account/me

Response

```json
{
  "id": "guid",
  "email": "user@example.com",
  "firstName": "John",
  "lastName": "Doe",
  "emailConfirmed": true,
  "roles": ["User"]
}
```

---

## Update Profile

PUT /account/profile

Request

```json
{
  "firstName": "John",
  "lastName": "Doe"
}
```

---

## Change Password

PUT /account/change-password

Request

```json
{
  "currentPassword": "OldPass123!",
  "newPassword": "NewPass123!"
}
```

---

## Sessions (planned)

GET /account/sessions

DELETE /account/sessions/{id}

---

# USERS CONTROLLER

Authorization:

```text
Admin Only
```

Route:

```text
/api/users
```

---

## Get Users

GET /users

Response

```json
[
  {
    "id": "guid",
    "email": "user@example.com",
    "firstName": "John",
    "lastName": "Doe",
    "isActive": true,
    "emailConfirmed": true,
    "roles": ["User"]
  }
]
```

---

## Get User

GET /users/{id}

---

## Update User

PUT /users/{id}

```json
{
  "email": "user@example.com",
  "firstName": "John",
  "lastName": "Doe"
}
```

---

## Enable User

PUT /users/{id}/enable

---

## Disable User

PUT /users/{id}/disable

---

## Delete User

DELETE /users/{id}

Rules:

```text
Cannot delete self
Cannot delete last admin
```

---

## Get Roles

GET /users/{id}/roles

Response

```json
[
  "Admin",
  "User"
]
```

---

## Assign Role

POST /users/{id}/roles

```json
{
  "role": "Manager"
}
```

---

## Remove Role

DELETE /users/{id}/roles/{role}

---

## Reset Password

PUT /users/{id}/reset-password

```json
{
  "newPassword": "Password123!"
}
```

---

# HTTP STATUS GUIDELINES

```text
200 OK
201 Created
204 NoContent
400 BadRequest
401 Unauthorized
403 Forbidden
404 NotFound
409 Conflict
500 InternalServerError
```

---

# FUTURE API

Planned:

- Session Management
- Email Verification
- Forgot Password
- Reset Password
- Audit Logs
- Active Devices
- User Avatar Upload

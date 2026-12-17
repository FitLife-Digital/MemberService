# MemberService

Microservice for FitLife Digital responsible for the **Membership Management** bounded context (supporting subdomain): member CRUD, membership lifecycle/status, and publishing `MemberDeleted` integration events to RabbitMQ.

Built with **.NET 10**, **MongoDB**, **RabbitMQ**, **HashiCorp Vault**, **JWT Bearer auth**, and **NLog + Loki**.

## Responsibilities & Domain Rules

* Manages `Member` records and embedded `Membership` state (`Active`, `Paused`, `Cancelled`).
* Supports active-membership checks (`IsActive` / **BR02**) and role-based member administration (**BR09**).
* Enforces case-insensitive unique email addresses via a MongoDB unique index (`unique_email`).
* Publishes a persistent `MemberDeleted` event to RabbitMQ when a member is deleted so downstream services (e.g., `BookingService`) can clean up related bookings.

## Architecture & Dependencies

| Component | Details |
| :--- | :--- |
| **Runtime** | ASP.NET Core Web API (`net10.0`) |
| **Database** | MongoDB (`MemberDb`, collection: `members`) |
| **Messaging** | RabbitMQ topic exchange (`fitlife.members`, routing key: `member.deleted`) |
| **Secrets & Auth** | HashiCorp Vault KV v2 (`secret/jwt` -> `Issuer`, `Secret`), JWT Bearer (`fitlife-api` audience) |
| **Logging** | NLog to console, JSON file (`/app/logs/MemberService-log.json`), and Loki (`http://loki:3100`, label `app=MemberService`) |
| **API Docs** | Built-in OpenAPI (`MapOpenApi()`), enabled in `Development` |

## API Endpoints

All `/api/*` endpoints require a valid JWT bearer token. Enum values are serialized strictly as strings (`Active`, `Paused`, `Cancelled` — integers are rejected).

| Method | Route | Allowed Roles | Description | Responses |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/members` | `Admin`, `Trainer` | List all members | `200`, `401`, `403` |
| `GET` | `/api/members/me` | `Member` | Get the authenticated member via the `memberId` JWT claim | `200`, `401`, `403`, `404` |
| `GET` | `/api/members/{memberId}` | `Admin`, `Trainer`, `Member` | Get member by ID (`Member` can only access own ID) | `200`, `401`, `403`, `404` |
| `POST` | `/api/members` | `Admin` | Create a new member (starts with `Active` membership) | `201`, `400`, `401`, `403`, `409` |
| `PUT` | `/api/members/{memberId}` | `Admin` | Update member contact details | `200`, `400`, `401`, `403`, `404`, `409` |
| `GET` | `/api/members/{memberId}/membership` | `Admin`, `Member` | Get membership status (`Member` can only access own ID) | `200`, `401`, `403`, `404` |
| `PATCH` | `/api/members/{memberId}/membership` | `Admin` | Change membership status (`Active`, `Paused`, `Cancelled`) | `200`, `400`, `401`, `403`, `404` |
| `DELETE` | `/api/members/{memberId}` | `Admin` | Delete member and publish `MemberDeleted` event | `204`, `401`, `403`, `404` |
| `GET` | `/api/auth-test` | Any authenticated | Simple JWT validation test endpoint | `200`, `401` |
| `GET` | `/health` | Anonymous | Health check (`{ "status": "Healthy" }`) | `200` |

> **Membership `IsActive` rule:** Returns `true` only when `Status == Active` and `EndDate` is either `null` or today/future (UTC). Setting status to `Cancelled` sets `EndDate` to one month from today; `Active` and `Paused` reset `EndDate` to `null`.

### Request Payloads

**Create / Update Member** (`POST /api/members`, `PUT /api/members/{memberId}`):
```json
{
  "firstName": "Anna",
  "lastName": "Jensen",
  "email": "anna@example.com",
  "phone": "+45 12345678",
  "homeCenter": "Aarhus"
}
```
`firstName` and `lastName` are required (max 100 chars). `email` is required and validated. `phone` and `homeCenter` are optional.

**Update Membership Status** (`PATCH /api/members/{memberId}/membership`):
```json
{
  "status": "Paused"
}
```

## Messaging: `MemberDeleted` Event

Published with **publisher confirmations enabled**, `mandatory: true`, `persistent: true`, and `camelCase` JSON serialization.

* **Exchange:** `fitlife.members` (durable `Topic`)
* **Routing Key:** `member.deleted`
* **Message ID:** `eventId`

```json
{
  "eventId": "00000000-0000-0000-0000-000000000000",
  "eventType": "MemberDeleted",
  "eventVersion": "1.0.0",
  "occurredAt": "2026-12-17T10:00:00Z",
  "source": "MemberService",
  "correlationId": "<HttpContext.TraceIdentifier>",
  "data": {
    "memberId": "507f1f77bcf86cd799439011",
    "deletedBy": "<sub or NameIdentifier claim>"
  }
}
```

## Configuration

| Key / Environment Variable | Required | Default (`appsettings.json`) | Purpose |
| :--- | :--- | :--- | :--- |
| `VAULT_ADDR` | Yes | — | HashiCorp Vault address (checked at startup) |
| `VAULT_TOKEN` | Yes | — | Vault token used to read `secret/jwt` (checked at startup) |
| `MongoDB:ConnectionString` (`MongoDB__ConnectionString`) | Yes | `mongodb://localhost:27018` | MongoDB connection URI |
| `RabbitMQ:ConnectionString` (`RabbitMQ__ConnectionString`) | On `DELETE` | — | RabbitMQ AMQP connection URI |
| `RabbitMQ:Exchange` (`RabbitMQ__Exchange`) | On `DELETE` | `fitlife.members` | Topic exchange name |
| `RabbitMQ:RoutingKey` (`RabbitMQ__RoutingKey`) | On `DELETE` | `member.deleted` | Routing key for `MemberDeleted` |

Vault must contain a KV v2 secret at mount `secret`, path `jwt` with keys `Issuer` and `Secret`.

## Local Development

**Prerequisites:** .NET 10 SDK, MongoDB, HashiCorp Vault (with `secret/jwt`), and RabbitMQ (for delete events).

```bash
# Restore and build
dotnet restore
dotnet build --no-restore

# Run unit tests
dotnet test --no-build --verbosity normal

# Run locally (HTTP: http://localhost:5298, HTTPS: 

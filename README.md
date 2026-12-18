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
| `PATCH` | `/api/members/{memberId}/membership` | `Admin` | Change membership status (`Active`, `Paused`, `Cancelled`) | `200`, `400`, `401`, `403`, `404`, `409` (cancelled → active) |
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

# Run all tests (see the Tests section for categories)
dotnet test --no-build --verbosity normal

# Run locally (HTTP: http://localhost:5298, HTTPS:

## Tests

The test project `tests/MemberService.Tests` uses **MSTest 4.0.2**, **Moq 4.21.0** and **Testcontainers.MongoDb** (for the integration tests). Each test category has its own folder, and each folder has its own namespace (for example `MemberService.Tests.Controllers`).

### Running the tests

```bash
# All tests (the integration tests start a MongoDB container, so Docker must be running)
dotnet test

# Everything except the integration tests (no Docker needed)
dotnet test --filter "TestCategory!=Integration"

# Only the integration tests
dotnet test --filter "TestCategory=Integration"

# One category, selected by its folder namespace
dotnet test --filter "FullyQualifiedName~MemberService.Tests.Controllers"
```

If Docker is not available, the integration tests are reported as *Inconclusive* instead of failing, so the rest of the suite still runs in any environment.

### Test categories

* **Unit / Domain:** the `Member` and `Membership` rules in isolation: validation, status transitions, end dates and `IsActive`.
* **Controllers:** `MembersController` and `MemberServiceController`, with `IMemberRepository` and `IMemberEventPublisher` mocked with Moq. They check status codes, role- and ownership-based access, persistence calls and the published event.
* **Security:** reads the `[Authorize]` attributes on every endpoint, so a changed or missing role policy fails the build.
* **Validation:** the DataAnnotations on the request records, which `[ApiController]` applies to return 400 before an action runs.
* **Messaging:** the JSON contract of `MemberDeletedEvent`, which AuthService and BookingService depend on.
* **Integration:** `MemberRepository` against a real MongoDB 7 container. Covers the BSON mapping of `Member`/`Membership`, the case-insensitive unique email index, and update and delete.

| Category | Folder | Test cases |
|---|---|---|
| Unit tests – domain model | `tests/.../Unit/Domain/` | 33 |
| Controller tests | `tests/.../Controllers/` | 36 |
| Security / authorization tests | `tests/.../Security/` | 12 |
| Validation and contract tests (DTOs) | `tests/.../Validation/` | 10 |
| Messaging tests (RabbitMQ) | `tests/.../Messaging/` | 5 |
| Integration tests (MongoDB via Testcontainers) | `tests/.../Integration/` | 7 |
| **Total** | | **103** |

### Unit tests – domain model (33)

**`Unit/Domain/MemberTests.cs`** – MemberTests. Unit tests for the Member aggregate: creation rules and detail updates.

| Test | Cases |
|---|---|
| `NewMember_ShouldStoreDetails` | 1 |
| `NewMember_ShouldGetActiveMembershipWithSameId` | 1 |
| `NewMember_ShouldSetCreatedAtToNow` | 1 |
| `NewMember_OptionalFieldsCanBeNull` | 1 |
| `NewMember_BlankFirstName_ShouldThrow` | 2 |
| `NewMember_BlankLastName_ShouldThrow` | 1 |
| `NewMember_NameLongerThan100_ShouldThrow` | 1 |
| `NewMember_NameOf100Characters_ShouldBeAccepted` | 1 |
| `NewMember_InvalidEmail_ShouldThrow` | 3 |
| `NewMember_EmptyId_ShouldThrow` | 1 |
| `UpdateDetails_ShouldReplaceAllFields` | 1 |
| `UpdateDetails_InvalidEmail_ShouldKeepOldValues` | 1 |
| `UpdateDetails_ShouldNotChangeMembership` | 1 |

**`Unit/Domain/MembershipTests.cs`** – MembershipTests

| Test | Cases |
|---|---|
| `NewMembership_ShouldBeActive` | 1 |
| `PausedMembership_ShouldNotBeActive` | 1 |
| `CancelledMembership_ShouldNotBeActive` | 1 |
| `Membership_EmptyMemberId_ShouldThrowException` | 1 |
| `CancelledMembership_ShouldHaveEndDate` | 1 |
| `CancelledMembership_ShouldNotBeReactivated` | 1 |

**`Unit/Domain/MembershipTransitionTests.cs`** – MembershipTransitionTests. Unit tests for every allowed and forbidden membership status transition.

| Test | Cases |
|---|---|
| `NewMembership_ShouldStartToday_WithoutEndDate` | 1 |
| `Paused_ToActive_ShouldReactivate` | 1 |
| `Paused_ShouldNotHaveEndDate` | 1 |
| `Cancelled_EndDate_ShouldBeOneMonthAhead` | 1 |
| `Paused_ToCancelled_ShouldBeAllowed` | 1 |
| `Cancelled_ToPaused_ShouldBeAllowed_AndClearEndDate` | 1 |
| `Cancelled_ToActive_ShouldKeepCancelledState` | 1 |
| `UndefinedStatus_ShouldThrow` | 1 |
| `IsActive_DependsOnStatus` | 3 |

### Controller tests (36)

**`Controllers/MemberServiceControllerTests.cs`** – MemberServiceControllerTests. Controller tests for the auth-test endpoint used to confirm JWT validation.

| Test | Cases |
|---|---|
| `Get_AuthenticatedUser_ShouldReturnSuccessMessage` | 1 |
| `Get_AnonymousIdentity_ShouldReportNotAuthenticated` | 1 |

**`Controllers/MembersControllerEdgeCaseTests.cs`** – MembersControllerEdgeCaseTests. Controller tests for the paths not covered in MembersControllerTests: updates, the member's own profile, membership access and delete side effects.

| Test | Cases |
|---|---|
| `GetMe_ShouldReturnOwnProfile` | 1 |
| `GetMe_WithoutMemberIdClaim_ShouldForbid` | 1 |
| `GetMe_MemberRemoved_ShouldReturnNotFound` | 1 |
| `GetById_MemberReadingOwnProfile_ShouldReturnOk` | 1 |
| `Create_ShouldPersistMemberWithRequestValues` | 1 |
| `Create_ShouldPointLocationToGetById` | 1 |
| `Create_DuplicateEmail_ShouldNotPersist` | 1 |
| `Update_ShouldChangeDetailsAndSave` | 1 |
| `Update_KeepingOwnEmail_ShouldNotConflict` | 1 |
| `Update_EmailUsedByAnotherMember_ShouldReturnConflict` | 1 |
| `Update_UnknownMember_ShouldReturnNotFound` | 1 |
| `GetMembership_OtherMember_ShouldForbid` | 1 |
| `GetMembership_AdminUnknownMember_ShouldReturnNotFound` | 1 |
| `UpdateMembershipStatus_UnknownMember_ShouldReturnNotFound` | 1 |
| `UpdateMembershipStatus_Cancelled_ShouldSetEndDateAndSave` | 1 |
| `UpdateMembershipStatus_ReactivatingCancelled_ShouldReturnConflictAndNotSave` | 1 |
| `Delete_ShouldRemoveFromRepositoryBeforePublishing` | 1 |
| `Delete_EventShouldCarryContractFields` | 1 |
| `Delete_UnknownMember_ShouldNotDeleteOrPublish` | 1 |
| `Delete_PublisherFails_ShouldSurfaceError` | 1 |

**`Controllers/MembersControllerTests.cs`** – MembersControllerTests

| Test | Cases |
|---|---|
| `GetAll_ShouldReturnMembers` | 1 |
| `GetById_ExistingMember_ShouldReturnOk` | 1 |
| `GetById_MissingMember_ShouldReturnNotFound` | 1 |
| `GetById_OtherMember_ShouldReturnForbid` | 1 |
| `Create_NewMember_ShouldReturnCreated` | 1 |
| `Create_DuplicateEmail_ShouldReturnConflict` | 1 |
| `GetMembership_OwnMembership_ShouldReturnOk` | 1 |
| `UpdateMembershipStatus_Paused_ShouldReturnOk` | 1 |
| `UpdateMembershipStatus_MissingStatus_ShouldReturnBadRequest` | 1 |
| `UpdateMembershipStatus_InvalidStatus_ShouldReturnBadRequest` | 1 |
| `Delete_ExistingMember_ShouldPublishEvent` | 1 |
| `Delete_MissingMember_ShouldReturnNotFound` | 1 |
| `GetAll_AsTrainer_ShouldReturnMembers` | 1 |
| `GetById_AsTrainer_ShouldReturnOk` | 1 |

### Security / authorization tests (12)

**`Security/JwtValidationTests.cs`** – JwtValidationTests

| Test | Cases |
|---|---|
| `MemberServiceController_ShouldRequireAuthorization` | 1 |

**`Security/RoleAuthorizationTests.cs`** – RoleAuthorizationTests. Security tests: verify the role policy declared on every endpoint, so a changed or removed [Authorize] attribute is caught before deployment.

| Test | Cases |
|---|---|
| `Endpoint_ShouldRequireExpectedRoles` | 7 |
| `GetById_ShouldAllowAdminTrainerAndMember` | 1 |
| `NoEndpoint_ShouldAllowAnonymousAccess` | 1 |
| `EveryMembersEndpoint_ShouldDeclareAuthorize` | 1 |
| `MembersController_ShouldBeAnApiController` | 1 |

### Validation and contract tests (DTOs) (10)

**`Validation/RequestValidationTests.cs`** – RequestValidationTests. Validation tests: the request DTOs are positional records, so the DataAnnotations sit on the constructor parameters. [ApiController] model validation reads them there and returns 400 before the controller runs; these tests apply the same attributes to each value.

| Test | Cases |
|---|---|
| `CreateRequest_Valid_ShouldPass` | 1 |
| `CreateRequest_MissingFirstName_ShouldFail` | 1 |
| `CreateRequest_MissingLastName_ShouldFail` | 1 |
| `CreateRequest_InvalidEmail_ShouldFail` | 1 |
| `CreateRequest_NameOver100Characters_ShouldFail` | 1 |
| `CreateRequest_PhoneAndHomeCenter_ShouldBeOptional` | 1 |
| `UpdateRequest_Valid_ShouldPass` | 1 |
| `UpdateRequest_MissingEmail_ShouldFail` | 1 |
| `StatusRequest_MissingStatus_ShouldFail` | 1 |
| `StatusRequest_WithStatus_ShouldPass` | 1 |

### Messaging tests (RabbitMQ) (5)

**`Messaging/MemberDeletedEventContractTests.cs`** – MemberDeletedEventContractTests. Contract tests: AuthService and BookingService read this JSON, so the field names and nesting of MemberDeleted must not change unnoticed.

| Test | Cases |
|---|---|
| `Serialized_ShouldContainAllTopLevelFields` | 1 |
| `Serialized_DataShouldContainMemberIdAndDeletedBy` | 1 |
| `RoundTrip_ShouldPreserveValues` | 1 |
| `Event_WithoutDeletedBy_ShouldSerializeNull` | 1 |
| `Records_WithSameValues_ShouldBeEqual` | 1 |

### Integration tests (MongoDB via Testcontainers) (7)

**`Integration/MemberRepositoryIntegrationTests.cs`** – MemberRepositoryIntegrationTests. Integration tests: MemberRepository against a real MongoDB started in Docker by Testcontainers. Marked Inconclusive when Docker is unavailable.

| Test | Cases |
|---|---|
| `Create_ThenGetById_ShouldRoundTripAllFields` | 1 |
| `GetById_Unknown_ShouldReturnNull` | 1 |
| `GetAll_ShouldReturnEveryMember` | 1 |
| `GetByEmail_ShouldIgnoreCase` | 1 |
| `Create_DuplicateEmailDifferentCase_ShouldBeRejectedByIndex` | 1 |
| `Update_ShouldPersistChanges` | 1 |
| `Delete_ShouldRemoveMember` | 1 |

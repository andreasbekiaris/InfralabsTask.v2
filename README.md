# Shipment Route Tracking API

A .NET 8 Web API built on top of the v1 Position Tracking task. It manages geographic positions, planned routes between them, and shipments travelling those routes — using SQL Server with raw SQL (no Entity Framework), the repository pattern, `async/await` end-to-end, and an atomic database-level state machine for shipment status transitions.

---

## Stack

- **.NET 8 Web API** (ASP.NET Core)
- **SQL Server** via `Microsoft.Data.SqlClient` (raw SQL, parameterized)
- **xUnit + Moq** for unit testing
- **Swagger** (development environment only)

---

## Domain

```
positions  →  routes  →  shipments
 (anchor)    (origin+dest)   (lifecycle: pending → in_transit → delivered | cancelled)
```

Three tables, two foreign-key relationships, one status machine. Distance between positions is computed with the **Haversine formula** at query time — it is not stored on the row.

---

## Endpoints

### Positions — `/api/positions`

| Method | Path | Purpose |
|---|---|---|
| `GET`  | `/api/positions` | List all positions, ordered by `pos_name` |
| `POST` | `/api/positions` | Insert a new position |
| `GET`  | `/api/positions/{name}/distance` | Distance from `{name}` to every other position |

### Routes — `/api/routes`

| Method | Path | Purpose |
|---|---|---|
| `GET`  | `/api/routes` | All routes (JOIN with `positions`, includes `distance_km` and `active_shipment_count`) |
| `GET`  | `/api/routes/{route_name}` | Single route by name |
| `POST` | `/api/routes` | Create a new route between two existing positions |

### Shipments — `/api/shipments`

| Method | Path | Purpose |
|---|---|---|
| `POST`  | `/api/shipments` | Create a shipment on an existing route (status starts at `pending`) |
| `GET`   | `/api/shipments/{tracking_code}` | Single shipment with full route + position info (3-table JOIN) |
| `PATCH` | `/api/shipments/{tracking_code}/status` | Transition shipment status |

---

## Status Machine

```
   ┌───────────┐
   │  pending  │──────────────────┐
   └─────┬─────┘                  │
         │                        ▼
         ▼                  ┌───────────┐
   ┌───────────┐            │ cancelled │ (terminal)
   │ in_transit│──────────▶ └───────────┘
   └─────┬─────┘
         ▼
   ┌───────────┐
   │ delivered │ (terminal)
   └───────────┘
```

| From → To | Allowed |
|---|---|
| `pending` → `in_transit`, `cancelled` | ✅ |
| `in_transit` → `delivered`, `cancelled` | ✅ |
| `delivered` → anything | ❌ (`422`) |
| `cancelled` → anything | ❌ (`422`) |
| anything → unknown status | ❌ (`422`) |

---

## HTTP Status Codes

| Code | When |
|---|---|
| `200 OK` | Successful `GET` and `PATCH` |
| `201 Created` | Successful `POST` |
| `400 Bad Request` | Validation failure (null/empty fields, lat/lon out of range, same origin/dest) |
| `404 Not Found` | Resource doesn't exist (`GET`/`PATCH` on missing `tracking_code` or `route_name`) |
| `409 Conflict` | Duplicate unique value (route name, tracking code, position name) |
| `422 Unprocessable Entity` | Semantically invalid (unknown status, illegal transition, FK reference not found) |
| `500 Internal Server Error` | Unhandled DB or runtime exception |

---

## Architecture Decisions

**Repository pattern.** All SQL lives in `Repositories/` behind three interfaces (`IPositionRepository`, `IRouteRepository`, `IShipmentRepository`). Controllers receive these via constructor injection and contain only validation, HTTP shaping, and logging — no SQL. This is what makes the controller tests runnable without a database: every test under `Tests/` uses Moq against the interface.

**Async/await end-to-end.** Every DB call uses the async variants (`OpenAsync`, `ExecuteReaderAsync`, `ExecuteNonQueryAsync`, `ExecuteScalarAsync`). Every controller action returns `Task<ActionResult<T>>`. No `.Result` or `.Wait()` anywhere in the project.

**Startup validation.** The connection string is bound via `IOptions<ConnectionStringOptions>` with `[Required]` plus `.ValidateDataAnnotations().ValidateOnStart()`. A missing or empty `ConnectionStrings:DefaultConnection` throws at `builder.Build()` — not on the first request. A misconfigured app fails fast and visibly.

**Result enums instead of exceptions for expected failures.** Repositories return `InsertResult` (`Success`, `DuplicateKey`, `ReferenceNotFound`) and `StatusTransitionResult` (`Success`, `NotFound`, `InvalidTransition`). Controllers map these to the correct HTTP status code. Exceptions are reserved for *unexpected* failures (connection lost, schema mismatch, etc.) and become `500`s in the global `try/catch` of each action.

**Atomic status transition.** The `PATCH` endpoint enforces the state machine at the database level, not in application code:

```sql
UPDATE shipments
SET    status = @NewStatus, updated_at = GETUTCDATE()
WHERE  tracking_code = @Code
  AND  status IN (@From0, @From1, ...);   -- allowed source states only
```

If `ExecuteNonQueryAsync` returns `0` rows, a follow-up `SELECT COUNT(*)` disambiguates between "tracking code not found" (`404`) and "shipment exists but transition is illegal" (`422`). Two concurrent `PATCH` requests cannot both succeed — the second matches `0` rows because the first has already moved `status` out of the allowed set. No application-level locking is needed.

---

## SQL — Example JOIN

`GET /api/routes` joins three tables and uses a correlated subquery to count active shipments per route:

```sql
SELECT r.route_id, r.route_name, r.origin_name, r.dest_name, r.created_at,
       o.pos_lat AS origin_lat, o.pos_lon AS origin_lon,
       d.pos_lat AS dest_lat,   d.pos_lon AS dest_lon,
       (SELECT COUNT(*) FROM shipments s
        WHERE s.status IN ('pending','in_transit')
          AND s.route_id = r.route_id) AS active_shipment_count
FROM   routes r
JOIN   positions o ON o.pos_name = r.origin_name
JOIN   positions d ON d.pos_name = r.dest_name
ORDER  BY r.route_name;
```

The four lat/lon columns are read into the repository and passed to `DistanceCalculator.CalculateDistance(...)` — distance is computed in C#, not stored on the row.

`GET /api/shipments/{tracking_code}` follows the same pattern but joins `shipments → routes → positions (origin) → positions (dest)`. See `SqlShipmentRepository.GetByTrackingCodeAsync`.

---

## Database Schema

```sql
CREATE TABLE positions (
    pos_name NVARCHAR(64) PRIMARY KEY NOT NULL,
    pos_lat  FLOAT        NOT NULL,
    pos_lon  FLOAT        NOT NULL
);

CREATE TABLE routes (
    route_id    INT IDENTITY(1,1) PRIMARY KEY,
    route_name  NVARCHAR(128) NOT NULL UNIQUE,
    origin_name NVARCHAR(64)  NOT NULL REFERENCES positions(pos_name),
    dest_name   NVARCHAR(64)  NOT NULL REFERENCES positions(pos_name),
    created_at  DATETIME2     NOT NULL DEFAULT GETUTCDATE()
);

CREATE TABLE shipments (
    shipment_id   INT IDENTITY(1,1) PRIMARY KEY,
    tracking_code NVARCHAR(32)  NOT NULL UNIQUE,
    route_id      INT           NOT NULL REFERENCES routes(route_id),
    status        NVARCHAR(16)  NOT NULL DEFAULT 'pending',
                  -- allowed values: pending | in_transit | delivered | cancelled
    created_at    DATETIME2     NOT NULL DEFAULT GETUTCDATE(),
    updated_at    DATETIME2     NOT NULL DEFAULT GETUTCDATE()
);
```

---

## Setup

1. **Clone** the repository.

2. **Configure** the connection string in `appsettings.json`:

   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Server=localhost\\SQLEXPRESS;Database=InfralabsDB;Trusted_Connection=True;TrustServerCertificate=True;"
     }
   }
   ```

3. **Create the schema** by running the SQL above in your target database.

4. **Restore, run, test:**

   ```bash
   dotnet restore
   dotnet run        # Swagger UI on /swagger in Development
   dotnet test       # all controller + Haversine tests, no DB required
   ```

---

## Tests

All controller logic is covered with Moq against the repository interfaces — **no test touches a real database**.

| File | Covers |
|---|---|
| `GeoHelperTests.cs` | 7 Haversine cases: same point, real-world distance (Athens→London ≈ 2395 km), antipodes, date-line crossing, pole-to-pole, longitude irrelevance at the pole, symmetry (`A→B == B→A`) |
| `PositionsControllerTests.cs` | `GET` (data / empty / `500`), `POST` (invalid name / invalid coords / duplicate / success / `500`), `GET distance` (origin not found / real coords / empty / `500`) |
| `RoutesControllerTests.cs` | `GET` all and by name (found / not found), `POST` (invalid fields, same origin/dest, duplicate, FK not found, success, `500`) |
| `ShipmentsControllerTests.cs` | `POST` (invalid / duplicate / route not found / success), `GET` (found / not found), `PATCH` (unknown status, shipment missing, invalid transition, correct `from`-list passed to the repo, success) |

The `PATCH` test that captures the `IReadOnlyCollection<string>` argument via `Callback` verifies that the controller passes the correct set of allowed source states for each target status — without that test, a regression in the state machine would silently pass.

---

## Logging

`ILogger<T>` via constructor injection on every controller:

- **Information** — successful insert and status transition (with `tracking_code` or `route_name`)
- **Warning** — `404` lookups, duplicate-conflict attempts, FK-reference-not-found
- **Error** — every caught exception with the exception object attached

---

## Bonus Items Not Implemented

- Docker / `docker-compose` with a SQL Server service
- Pagination on `GET /api/routes` (`?page=`, `?pageSize=`, `X-Total-Count` header)
- `GET /api/shipments?status=...` filter
- Integration tests against a real SQL Server (e.g. via TestContainers)

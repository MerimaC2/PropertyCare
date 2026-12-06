# PropertyCare (e-Kvarovi)

Web application for digital management of fault reports and service interventions
in buildings (offices, residential complexes, warehouses).

Roles: **Reporter** (files fault requests), **Technician** (resolves work orders),
**Administrator** (triage, assignment, facilities management).

## Tech stack

- **Backend:** ASP.NET Core Web API (.NET 10), Clean Architecture
  (Domain / Application / Infrastructure / API), CQRS with MediatR,
  FluentValidation, EF Core (SQL Server), JWT + refresh tokens
- **Frontend:** Angular (NgModules + lazy loading), Angular Material, RxJS
- **Database:** SQL Server (LocalDB in development)

## Project structure

```
backend/    ASP.NET Core solution (PropertyCare.Backend.slnx)
frontend/   Angular application
```

## Prerequisites

- **.NET 10 SDK**
- **Node.js 20+** and npm
- **SQL Server LocalDB** (ships with Visual Studio; the default `MSSQLLocalDB` instance is used)

## Running locally

### Backend

```bash
cd backend
dotnet run --project PropertyCare.API --launch-profile https
```

- API: https://localhost:7260 (Swagger UI at /swagger in Development)
- On first run the database is migrated and seeded with demo data automatically.
  Demo data (users, requests and three scheduled jobs) is only added to an **empty** database.
  An older `PropertyCareDb` still gets every new table from the migrations, but no demo jobs:
  delete it (or restore `db-backups/PropertyCareDb.bak`) to start from the full demo data.
- The scheduled jobs (recurring inspections, a daily reminder about requests left in NEW) run
  inside the API as a background service, so nothing else needs to be started.
  *Administrator → System → Scheduled jobs* shows them and can run one at once.
- Connection string and JWT settings live in `PropertyCare.API/appsettings.Development.json`.
- First run only — trust the local HTTPS certificate so the browser accepts API calls:

  ```bash
  dotnet dev-certs https --trust
  ```

### Frontend

```bash
cd frontend
npm install
npm start
```

- App: http://localhost:4200
- API base URL is configured in `src/environments/environment.development.ts`.

## Demo logins (seeded)

| Role          | Email                       | Password     |
|---------------|-----------------------------|--------------|
| Administrator | admin@propertycare.ba       | Admin123!    |
| Technician    | technician1@propertycare.ba | Tech123!     |
| Technician    | technician2@propertycare.ba | Tech123!     |
| Reporter      | reporter1@propertycare.ba   | Reporter123! |
| Reporter      | reporter2@propertycare.ba   | Reporter123! |

## Tests

```bash
cd backend
dotnet test
```

```bash
cd frontend
npx ng test --watch=false
```

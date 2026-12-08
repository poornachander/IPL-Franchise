# IPL Franchise Merchandise Store

An ASP.NET Core Web API and React TypeScript implementation of the IPL franchise merchandise assessment.

## Run locally

### Backend

```powershell
dotnet restore
dotnet run --project src/Ipl.Store.Api
```

The API listens on the URL printed by ASP.NET Core. Open `/openapi/v1.json` in Development.

### Frontend

```powershell
cd frontend
npm install
npm run dev
```

The Vite dev server proxies `/api` to `http://localhost:5126`. The backend launch URL may differ; update `frontend/vite.config.ts` if needed.

### Docker

```powershell
docker compose up --build
```

UI: `http://localhost:5173`; API: `http://localhost:8080`; health: `/health/live` and `/health/ready`.

## Test

```powershell
dotnet test IplMerchandise.slnx
cd frontend
npm install
npm run build
npm run lint
```

## API

- `GET /api/v1/products?name=&type=&franchise=&pageSize=&continuationToken=`
- `GET /api/v1/products/{id}`
- `PATCH /api/v1/products/{id}` with `If-Match`
- `GET /api/v1/carts/{userId}`
- `PUT /api/v1/carts/{userId}/lines`
- `DELETE /api/v1/carts/{userId}/lines/{productId}` with `X-Request-ID`
- `POST /api/v1/carts/{userId}/checkout`
- `GET /api/v1/users/{userId}/orders?from=&to=&pageSize=&continuationToken=`

Cart changes require a unique `RequestId`; checkout uses `OrderId` as the idempotency key. Both UTC API timestamps and IST UI formatting are supported. Problem responses use `application/problem+json` and include a correlation ID.
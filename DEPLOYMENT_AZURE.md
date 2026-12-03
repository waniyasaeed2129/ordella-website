# Ordella — Azure Deployment (Deliverable 4)

Target architecture:

| Azure resource | Purpose |
|---|---|
| **Azure App Service** (Linux or Windows, .NET 8) | Hosts the ASP.NET Core MVC app |
| **Azure SQL Database** | Replaces LocalDB (same EF Core / Dapper code, only the connection string changes) |
| **Azure SignalR Service** *(optional)* | Offloads SignalR connections; enabled automatically when `Azure:SignalR:ConnectionString` is set |

What the code already does for Azure:
- `EnableRetryOnFailure` on the SQL Server provider (Azure SQL transient faults).
- `/health` endpoint (`AddHealthChecks().AddDbContextCheck`) for App Service **Health check**.
- Conditional `AddAzureSignalR()` in `Program.cs` — local runs use in-process SignalR.
- `Database:MigrateOnStartup` switch to apply EF Core migrations on start-up.
- `appsettings.Production.json` contains **empty** placeholders. Real secrets go in App Service configuration, never in Git.
- `.github/workflows/azure-webapp.yml` — CI/CD deployment with GitHub Actions.
- `GuestOrders:AlwaysSecureCookie=true` in Production, so the guest order cookie is always `Secure`
  (App Service terminates TLS in front of the app).
- `wwwroot/uploads` is excluded from `dotnet publish`, so local test images are never deployed.

> **Nothing has been deployed to Azure by this deliverable.** Creating the resources below uses your
> subscription and may cost money (Basic SQL and a B1 plan are paid tiers). Use free tiers or delete
> the resource group (`az group delete -n ordella-rg`) after the demo.

---

## Option A — Visual Studio 2022 (easiest for the demo)

1. Right-click the project → **Publish** → **Azure** → **Azure App Service (Windows)** → sign in.
2. **Create new** App Service: name `ordella-<yourname>`, resource group `ordella-rg`, plan **F1 Free** or **B1**.
3. On the *Service Dependencies* step add **Azure SQL Database** → create new server + database (`OrdellaDb`).
   Visual Studio stores the connection string as `DefaultConnection` in App Service settings.
4. Publish settings → **Database** → tick *Use this connection string at runtime* and
   **Entity Framework Migrations → Apply this migration on publish**.
5. Click **Publish**. The site opens at `https://ordella-<yourname>.azurewebsites.net`.

## Option B — Azure CLI

```bash
az login
az group create -n ordella-rg -l eastus

# SQL Server + database (Basic tier)
az sql server create -g ordella-rg -n ordella-sql-<unique> -u ordellaadmin -p '<StrongPassword123!>'
az sql db create -g ordella-rg -s ordella-sql-<unique> -n OrdellaDb --service-objective Basic
az sql server firewall-rule create -g ordella-rg -s ordella-sql-<unique> -n AllowAzure --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0

# App Service (B1 supports WebSockets; Free F1 works but SignalR falls back to long polling)
az appservice plan create -g ordella-rg -n ordella-plan --sku B1 --is-linux
az webapp create -g ordella-rg -p ordella-plan -n ordella-app-<unique> --runtime "DOTNETCORE:8.0"
az webapp config set -g ordella-rg -n ordella-app-<unique> --web-sockets-enabled true --generic-configurations '{"healthCheckPath": "/health"}'

# Connection string + settings (stored encrypted in Azure, not in the repo)
az webapp config connection-string set -g ordella-rg -n ordella-app-<unique> -t SQLAzure \
  --settings DefaultConnection='Server=tcp:ordella-sql-<unique>.database.windows.net,1433;Database=OrdellaDb;User ID=ordellaadmin;Password=<StrongPassword123!>;Encrypt=True;'
az webapp config appsettings set -g ordella-rg -n ordella-app-<unique> --settings Database__MigrateOnStartup=true

# Deploy
dotnet publish -c Release -o publish
cd publish && zip -r ../ordella.zip . && cd ..
az webapp deploy -g ordella-rg -n ordella-app-<unique> --src-path ordella.zip --type zip
```

> The project ships its EF migrations (`Migrations/`), so do **not** run `Add-Migration`.
> `Database__MigrateOnStartup=true` creates or upgrades the Azure SQL schema on first start.
> The migrations only add columns and tables and back-fill data; they never drop or reset anything.
> If the Azure database was created earlier from your own migration, run `Database/baseline-existing-database.sql`
> against it once first (see README).

### Optional: Azure SignalR Service
```bash
az signalr create -g ordella-rg -n ordella-signalr-<unique> --sku Free_F1 --service-mode Default
az signalr key list -g ordella-rg -n ordella-signalr-<unique> --query primaryConnectionString -o tsv
az webapp config appsettings set -g ordella-rg -n ordella-app-<unique> --settings Azure__SignalR__ConnectionString='<value from previous command>'
```

## Recommended App Service settings
| Setting | Value | Why |
|---|---|---|
| `Ordella__TimeZone` | `Asia/Karachi` (Windows plans can also use `Pakistan Standard Time`) | Business time zone for the order calendar. Data stays in UTC. |
| `GuestOrders__AlwaysSecureCookie` | `true` (already in `appsettings.Production.json`) | Secure guest order cookie |
| `Ordella__ContactEmail` | optional | Shows a *Contact* link in the public footer |
| `Uploads__PhysicalPath` | see below | Durable upload storage |
| `Database__MigrateOnStartup` | `true` for the first deployment | Applies migrations |

## Uploaded images on Azure
By default, images are saved to `wwwroot/uploads/shops` and `wwwroot/uploads/products` and the database stores
the relative URL (e.g. `/uploads/products/<guid>.webp`). On App Service:

- **Run-from-package / ZIP deploy** (`WEBSITE_RUN_FROM_PACKAGE=1`) makes `wwwroot` **read-only**, so uploads would fail.
  Store uploads outside the package instead:
  - Windows: `Uploads__PhysicalPath=D:\home\data\ordella-uploads`
  - Linux: `Uploads__PhysicalPath=/home/data/ordella-uploads`

  `/home` (`D:\home`) is persistent, shared storage. The app serves that folder at `/uploads/...` automatically (`Program.cs`).
- Redeploying never overwrites uploads, because uploads are excluded from the publish output.
- **Recommended for production / scale-out: Azure Blob Storage.** Put the files in a Blob container (optionally
  behind Azure CDN / Front Door) and store the blob URL. Only `ImageStorageService` (`IImageStorageService`)
  would need a Blob implementation; controllers and views already work with URLs. This was not implemented
  for the prototype, to avoid a storage-account dependency and its cost.

## Data protection keys
Identity cookies, anti-forgery tokens and the session cookie are encrypted with ASP.NET Core Data Protection.
App Service persists the key ring automatically in `%HOME%\ASP.NET\DataProtection-Keys`, so sellers stay signed in
across restarts. Guest order access does **not** depend on these keys: the cookie holds random tokens whose SHA-256 hashes
are stored in SQL. If you move to multiple instances outside App Service, persist keys to Blob Storage
(`PersistKeysToAzureBlobStorage`).

## Sessions and cache on Azure
Sessions and `IMemoryCache` are stored in the web server's memory. With one instance (the
default) this works as-is. If you scale out to several instances, keep **ARR affinity** ON
(default) so a user stays on the same instance, or switch the session store to
Azure Cache for Redis (`AddStackExchangeRedisCache`).

## Verify after deployment
- `https://<app>.azurewebsites.net/health` returns `Healthy`.
- Register a seller, upload a logo, publish a shop, place an order from a private window → the seller sees a live toast.
- Open the tracking link on a phone; set the order to *Delivered* → the phone updates live.
- Restart the App Service → the uploaded images and the customer's *My orders* list are still there.

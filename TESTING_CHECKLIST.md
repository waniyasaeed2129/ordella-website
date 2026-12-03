# Ordella — Deliverable 4 Testing Checklist

**Legend:**
- ✅ = executed and passed (environment noted below)
- 🔲 = to be performed by the student on Windows / Visual Studio / Azure (**not executed here**)

**Test environment used:**
- Linux, .NET SDK 8.0.134.
- **SQL Server 2022** (Docker container) instead of LocalDB, because LocalDB is Windows-only. LocalDB runs the same SQL Server engine, but a run on LocalDB itself was **not** performed.
- Chromium driven by Playwright.
- `Ordella:TimeZone=Asia/Karachi`.
- Test date: 3 Dec 2026.

Scripts are in `tests/e2e/` (see the README there).

## 1. Build and database
| # | Test | Result |
|---|---|---|
| 1.1 | `dotnet build`: 0 errors | ✅ |
| 1.2 | `dotnet publish -c Release` succeeds; `wwwroot/uploads` test files are **not** included in the output | ✅ |
| 1.3 | Fresh database: both migrations applied at start-up (`Database:MigrateOnStartup=true`); `/health` returns `Healthy`; Seller role seeded | ✅ |
| 1.4 | **Upgrade with legacy data**: a database at the baseline schema with old shops, products (with categories, including messy " cakes ") and orders → upgrade migration applied → all rows kept, categories merged into sections, status events backfilled, defaults Other/Classic | ✅ |
| 1.5 | **Existing self-migrated database**: tables present, no history row → `Update-Database` fails at the first CREATE without touching data → `Database/baseline-existing-database.sql` (run twice; idempotent) → `Update-Database` applies only the upgrade → legacy shop/product kept, product placed in its section | ✅ |
| 1.6 | `Update-Database` on **SQL Server LocalDB** in Visual Studio | 🔲 |

## 2. End-to-end run: `tests/e2e/e2e-d4.js`, 93/93 passed
Run twice. Both runs used real browsers on fresh, separate test databases.
- Run (a): Development build.
- Run (b): **published Release build with `ASPNETCORE_ENVIRONMENT=Production`**. This run also asserted that the guest cookie is `Secure`.

| Area (brief test #) | What was checked | Result |
|---|---|---|
| Seller registration / login (3) | 4 sellers registered; duplicate email rejected case-insensitively; redirected to onboarding; login | ✅ |
| Niche onboarding | Question and 4 illustrated options; category stored; suggested sections created | ✅ |
| Multi-seller (≥3 sellers / ≥3 shops) | 4 sellers and 4 shops (Cooking & Baking, Crafts & Painting, Clothing & Shoes, Other); two shops with the same name got unique slugs `sara-bakes` / `sara-bakes-2` | ✅ |
| Templates | Patisserie, Atelier, Editorial and Classic render their own structures (hero card + pills; collection index + gallery; tabs + lead look; banner + chips); template change and accent colour later in Settings | ✅ |
| Sections | Add, rename, move up, hide, delete, duplicate name rejected; storefront nav in seller order; hidden and empty sections and their products not shown; section filter; unsectioned products under "More …" | ✅ |
| Shop and product creation with uploads (4) | Logo and banner (PNG/JPG), products with WebP/JPEG/PNG → `/uploads/products/<32-hex>.<ext>`; images render publicly | ✅ |
| Upload security | Server rejects a text file named `.jpg`, a GIF, and JPEG bytes named `.png` (client checks bypassed); `../../../evil.jpg` saved under a random name inside uploads; replaced product image and replaced banner deleted from disk | ✅ |
| Guest shopping (5) | No account; storefront has no Dashboard, Account, Sign-in or Create-shop links; unpublished shop is 404 for guests (owner preview works) | ✅ |
| Cart quantities (6) | Add with quantity, increment, update, remove, totals (2×2400 + 3×650 = 6,750); cart count in header; separate cart per storefront | ✅ |
| Guest checkout (7) | Browser-side validation blocks an empty form (no POST); order placed → confirmation at `/shop/{slug}/orders/{number}` with thank-you, reference, store, items, address, status, and Track / History / Continue links; cart emptied | ✅ |
| Persistence (8) | Order saved in SQL Server with item snapshot and status events | ✅ |
| Back / Refresh (9) | Refresh on confirmation; Back returns to the storefront, not an error page | ✅ |
| History after closing the browser (10) | Session cookies dropped, persistent cookie kept → *My orders* still lists both orders | ✅ |
| Guest isolation (11) | Second guest sees no orders; order number alone → 404; random 43-character token → 404; shop A token under shop B URL → 404; tracking link opens the order on another browser; SignalR `TrackOrder` with a fake token is rejected | ✅ |
| Cookie security | `.Ordella.Orders.{shopId}`: HttpOnly, SameSite=Lax, Path=/shop, about 180 days; Secure in Production | ✅ |
| Seller-only navigation (12) | Sidebar has Dashboard, My Shop, Products, Orders, Order Calendar, Notifications, Shop Settings; no cart anywhere in the seller UI; guests sent to login for `/Dashboard` | ✅ |
| Status updates (13) | In Progress and **Delivered** saved and pushed live to the open customer page; timeline marks Delivered as current; Completed is final; invalid status rejected; orders never deleted | ✅ |
| Seller isolation | Seller B gets 404 for seller A's product edit/delete, section delete, order view and status change; cannot assign a product to A's section; B's dashboard shows only B's data | ✅ |
| Calendar (14) | Today's count; pick a day → orders with status controls; previous month (November) and next month (January 2027) | ✅ |
| SignalR, two sessions (15) | Seller A gets a toast and the bell increments live when a guest orders; seller B receives nothing | ✅ |
| Cache invalidation (16) | Product rename and price change visible immediately; hidden product disappears; settings and theme change visible immediately; two same-named shops never mix products | ✅ |
| Price integrity | Price changed after add-to-cart → order charged the current database price | ✅ |
| Existing D4 features (17) | Generic repository, view components, session cart, SignalR, cache, `/health`, legacy `/Home/Store?slug=` URL → 301 | ✅ |
| Dashboard and notifications | Revenue 7,650, total 2, pending 1, completed 1 from real data; notifications list new orders and status changes | ✅ |
| Front-end health | No JavaScript errors and no missing CSS/JS/image files on any visited page (Google Fonts excluded) | ✅ |

## 3. Calendar time zone and history: `tests/e2e/calendar-timezone.js`, 6/6 passed
Orders inserted with SQL for this check:
- 30 Nov 20:00 UTC and 30 Nov 18:30 UTC for shop 1.
- 15 Jun 2025 for shop 1.
- 30 Nov 20:00 UTC for shop 2.

| Check | Result |
|---|---|
| 20:00 UTC on 30 Nov appears on **1 Dec** (Asia/Karachi = UTC+5) | ✅ |
| 18:30 UTC on 30 Nov stays on 30 Nov (23:30 local) | ✅ |
| Shop 2's order not counted in shop 1's calendar | ✅ |
| June 2025 still reachable and shows its order; selecting the day lists it | ✅ |
| Invalid month query does not cause a server error | ✅ |

## 4. Other checks executed
| Check | Result |
|---|---|
| Production build: security headers (`nosniff`, `X-Frame-Options`, `Referrer-Policy`), friendly 404 page, error page shows no stack trace, static assets 200 | ✅ |
| Server logs after both E2E runs contain **no** tracking tokens or `/track/` URLs | ✅ |
| Visual review of screenshots: home, 4 templates, order tracking, dashboard, calendar, sections, onboarding, mobile (390 px) home, storefront and seller drawer | ✅ |

## 5. To do on the student's machine (not executed here)
| # | Test | Result |
|---|---|---|
| 5.1 | Visual Studio F5 with LocalDB: `Update-Database`, register, create a shop, upload images, place an order | 🔲 |
| 5.2 | Repeat the demo in Edge/Firefox and on a real phone | 🔲 |
| 5.3 | **Azure deployment (18)**: not deployed (requires your subscription and may incur charges). Readiness checked locally: Release publish, Production config, `/health`, migrations, Secure cookies. Follow `DEPLOYMENT_AZURE.md`, then check `/health`, a guest order and the SignalR toast on the live site. | 🔲 |

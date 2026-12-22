# Ordella — Deliverable 4 Implementation Guide (50% milestone)

Builds on Deliverable 3 (AJAX, Dapper, repositories, DI, Identity, layout sections, IIS).
This milestone has two parts:
1. The required technologies.
2. A complete workflow and UX refinement (guest ordering, templates, uploads, calendar, multi-seller).

## 1. Required technologies

| Requirement | Where | What it does in Ordella |
|---|---|---|
| **Generic repository** `IRepository<T>` / `Repository<T>` | `Repositories/Interfaces/IRepository.cs`, `Repositories/Repository.cs`, `Program.cs` | One EF Core repository for every entity, registered once as an open generic: `AddScoped(typeof(IRepository<>), typeof(Repository<>))`. Used by the dashboard, storefront, cart, order and cache code (`IRepository<Shop>`, `<Product>`, `<ShopSection>`, `<CustomerOrder>`, `<OrderStatusEvent>`, …). |
| **View components** | `ViewComponents/`, `Views/Shared/Components/` | `CartSummary`: the cart badge, rendered only in the storefront layout and per shop. `NotificationBell`: the seller's new-order count, updated live. `SalesSummary`: dashboard statistics and top products, from the cache. |
| **Sessions** | `Program.cs`, `Services/CartService.cs`, `Services/SessionExtensions.cs` | Shopping cart stored as JSON in the session, with **one cart per storefront** (`Ordella.Cart.{shopId}`). Orders are not kept in the session; they are saved to SQL Server. |
| **SignalR** | `Hubs/NotificationHub.cs`, `Services/NotificationService.cs`, `wwwroot/js/ordella-notifications.js` | New order → toast and bell for **that seller only** (`Clients.User(ownerId)`). Status change → the customer's order page timeline updates live. Customers join `order-{id}` only through `TrackOrder(token)`, which checks the secret token hash and its expiry, so no private data is broadcast. |
| **Azure** | `DEPLOYMENT_AZURE.md`, `appsettings.Production.json`, `.github/workflows/azure-webapp.yml` | App Service + Azure SQL, optional Azure SignalR Service, `/health` endpoint, SQL retry, migrate-on-startup switch, `Uploads:PhysicalPath`, Secure cookies. **Not deployed**: deployment needs the student's own subscription. |
| **In-memory cache** | `Services/ShopCacheService.cs`, `Services/CacheKeys.cs` | Storefront snapshot per shop (`storefront:{shopId}`). Sales summary and new-order count per shop. Showcase of published shops. Every key contains the shop id. Keys are evicted on any product, section, settings, publish, order or status change. |

## 2. Workflow and UX refinement

### Layouts and design
- Three layouts: public `_Layout`, seller `_SellerLayout` (sidebar plus mobile drawer) and customer `_StorefrontLayout`.
- One design system (`wwwroot/css/site.css`) in cream, gold and taupe, with editorial serif headings.
- Seller-specific styles are in `seller.css`; the four templates are in `storefront.css`.
- Shared partials:
  - `_Alerts` (success, error and info messages), `_EmptyState`, `_StatusBadge`, `_OrderTimeline`, `_ImageUpload`.
  - Breadcrumbs in the seller top bar and on storefront pages.
- Behaviour (`site.js`):
  - Loading buttons, confirmation prompts for deletes and final statuses.
  - Reveal-on-scroll, which respects `prefers-reduced-motion`.
- Accessibility: skip link, visible focus states, `aria-current`, `aria-live` regions.
- **Homepage**:
  - Hero "A little shop. A big idea." with *Create your shop* and *How it works* buttons.
  - Sections: About, How it works (3 steps), Features (5).
  - A showcase of **real published shops**. When there are none, it shows clearly labelled *Example layout* cards.
  - Final call to action and a footer.
  - No fake reviews or statistics.

### Sellers (multi-seller, multi-tenant)
- Registration is seller-only:
  - Unique email, enforced case-insensitively.
  - Rate-limited login and registration, with account lockout.
- **Onboarding** asks "What type of business are you creating?" using four illustrated cards. The answer is stored as `Shop.BusinessCategory`.
- Each business type gives a default **template** and **suggested sections**:

  | Business type | Template | Layout |
  |---|---|---|
  | Cooking & Baking | Patisserie | Rounded hero card, menu pills, square food cards with round add buttons |
  | Crafts & Painting | Atelier | Split hero with a tilted frame, sticky numbered collection index, matted gallery with museum labels |
  | Clothing & Shoes | Editorial | Full-bleed campaign hero, uppercase category tabs, lookbook grid with a 2×2 lead look, quick-add bar |
  | Other | Classic | Banner with an overlapping logo, chips with counts, 4-column cards, configurable accent colour |

  Each template has its own partial (`Views/Storefront/Themes/_*.cshtml`) and its own CSS block. All templates share `StorefrontPageViewModel`. The template can be changed later in *Shop Settings*.
- **Sections** (`ShopSection` table, unique per shop): create, rename, reorder (up/down), show/hide, delete. Deleting a section keeps its products but leaves them without a section. Hidden sections also hide their products from customers. Legacy `Product.Category` values were migrated into sections.
- **Products**:
  - Add or edit with an image upload and an assigned section; show or hide.
  - Deleting a product that already appears in orders hides it instead, so order history is kept.
- **Orders**:
  - Status filters and a details page with a timeline.
  - Status changes are validated against `OrderStatus.All`. *Completed* and *Cancelled* are final.
  - Orders are never deleted.
- **Order calendar**:
  - Monday-first monthly grid with an order count per day, previous/next/today navigation and any historical month.
  - Pick a day to see its orders, open them and change status.
  - Days are computed in `Ordella:TimeZone`, and the data is stored in UTC.
- **Dashboard** shows real figures: revenue (excluding cancelled orders), total, pending, delivered/completed, top products and recent orders.
- **Isolation**: every dashboard query filters by the signed-in owner's shop. Another seller's product, section or order id returns **404**.

### Customers (guests, no account)
- Routes:
  - `/shop/{slug}`, `/shop/{slug}/product/{id}`, `/shop/{slug}/cart`, `/shop/{slug}/checkout`
  - `/shop/{slug}/orders`, `/shop/{slug}/orders/{orderNumber}`, `/shop/{slug}/track/{token}`
  - Every redirect keeps the slug. The old `/Home/Store?slug=` URL returns a 301 to the new route.
- **Checkout** (name, email, phone, delivery address, notes):
  - Re-reads prices and availability from the database.
  - Stores a snapshot of item names and prices.
  - Records a `Received` status event.
  - Notifies the seller.
- **Guest order access**:
  - A 32-byte random token (`RandomNumberGenerator`, base64url, 43 characters) is created for each order. Only its **SHA-256 hash** is stored.
  - The browser keeps the tokens in a per-storefront cookie `.Ordella.Orders.{shopId}`: HttpOnly, SameSite=Lax, Path=/shop, Secure on HTTPS or in Production. The cookie lasts 180 days and its expiry slides forward on each visit.
  - The confirmation page shows the private tracking link so the customer can open the order on another device.
  - Order numbers are random, not sequential. Knowing an order number alone grants nothing.
  - Unknown, expired or other-shop tokens return 404. Tracking pages send `Referrer-Policy: no-referrer` and `no-store`.
- **Confirmation and tracking page**:
  - Thank-you message, reference, store name, item summary and delivery details.
  - Status timeline that updates live through SignalR.
  - *Track your order*, *My order history* and *Continue shopping* links.
- **Back/Refresh**: confirmation pages are GET (POST-redirect-GET). Client-side validation stops invalid checkouts before they post. Cart pages always reflect the session.

### Image uploads (`Services/ImageStorageService.cs`)
- Allowed formats: `.jpg .jpeg .png .webp`. The **file signature must match** the extension.
- Size limit: 5 MB (configurable).
- Files are saved with a GUID name under `uploads/shops` or `uploads/products`. The client's file name is never used, which prevents path traversal. A full-path check ensures files stay inside the uploads root.
- The database stores the relative URL. A replaced or removed file is deleted, but only if no other row still references it. The storefront cache is invalidated after every change.
- Uploads are excluded from `dotnet publish`, so test images are never deployed over real ones.

## Database migrations
- `20261203104858_InitialCreate`: the Deliverable 4 baseline schema.
- `20261203104937_StorefrontNichesSectionsGuestOrders`:
  - Adds the shop branding and niche fields, `ShopSections`, `Product.SectionId`, guest access columns, `DeliveryAddress`, `UpdatedAt` and `OrderStatusEvents`.
  - Changes Shop→Orders to `Restrict`, so deleting a shop never deletes order history.
  - **Backfills** sections from existing categories, and status events from existing orders.
  - Nothing is dropped and no data is lost.
- Databases created earlier with a self-made `Add-Migration`: run `Database/baseline-existing-database.sql` once, then `Update-Database` (see README). This was tested on a copy containing legacy data.

## Security summary
- Anti-forgery tokens on every POST.
- `[Authorize(Roles="Seller")]` on the dashboard, with an ownership check on every entity.
- Rate limiting on authentication.
- Security headers: `nosniff`, `X-Frame-Options`, `Referrer-Policy`.
- HTML encoding throughout (no `Html.Raw` of user input).
- Prices recalculated on the server.
- No cascading deletes into order history.
- Secrets live only in App Service settings or User Secrets.
- Tokens are never logged (checked by searching the server logs after the end-to-end run).

## Demo script (about 5 minutes)
1. Home page → *Create your shop* → register → choose **Cooking & Baking** → upload a logo and banner → the dashboard opens.
2. *Sections*: rename and reorder → *Products*: add two products with photos → *My Shop* → **Publish**.
3. Private window: open the store link (Patisserie template) → add to cart → change quantity → checkout.
4. Seller window: a live toast appears and the bell increments.
5. Customer: confirmation page → copy the tracking link → open it in another browser.
6. Seller: *Orders* → set **Delivered**. The customer's timeline moves live.
7. *Order Calendar*: today shows the order → pick the day → previous/next month.
8. Close and reopen the customer browser → *My orders* still lists the order.
9. Register a second seller choosing **Clothing & Shoes** to show the Editorial template and data isolation.
10. Open `/health`.


## 3. Update: photo editor, section font colours, new "How it works"

### Crop & edit photos before upload
- Files: `wwwroot/js/image-editor.js`, `wwwroot/css/image-editor.css`, `Views/Shared/_ImageUpload.cshtml`, `wwwroot/js/site.js`.
- After a logo, banner or product photo is chosen, an editor opens in the browser:
  - **Crop** with shapes (Banner 8:3, 16:9, Square, 4:5, 4:3, Original), drag to position, zoom (slider, mouse wheel or + / −),
    straighten (±15°), rotate 90° and flip.
  - **Filters**: Original, Vivid, Warm, Soft, Fade, Cool, Mono, with live thumbnails.
  - **Adjust**: brightness, contrast, saturation and warmth.
  - *Apply* puts the edited picture into the real `<input type="file">`, so the server still gets a normal `IFormFile`
    and checks type, size and content exactly as before. *Use as is* keeps the original.
- The banner opens on 8:3 (`Aspect: "banner"`), logo and product photos on Square. *Crop & edit image* reopens the editor
  (earlier settings are kept) and also works on the image that is already saved.
- Keyboard: arrow keys move the photo, + / − zoom, Esc closes. No external libraries.

### Section font colours (Shop Settings)
- `ShopSection.TitleColor` and `ShopSection.TextColor` (nullable `#RRGGBB`), migration `SectionFontColors`.
- *Shop Settings → Section font colours* lists every section with a heading colour and a text colour, a live preview and a
  *Default* button. Only the shop's own sections are updated; colours are validated on the server.
- The storefront applies them through CSS variables on that section only (`.has-title-color`, `.has-text-color` in
  `storefront.css`), in all four templates. Other sections and the rest of the page keep the template colours.

### Homepage "How it works"
- `Views/Home/_HowItWorks.cshtml`: three photo cards with live HTML mock-ups of the Create shop and Add products screens
  (laptop) and the store link (phone), a *Step* pill and an icon next to each title. Backgrounds and product photos are in
  `wwwroot/images/how/`.

After updating, run `Update-Database` (or set `Database:MigrateOnStartup=true`) to add the two new columns.

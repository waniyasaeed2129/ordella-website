# End-to-end tests (Playwright, Node.js)

These scripts drive a real Chromium browser against a running Ordella instance with a **fresh, empty test database**.
Never point them at a database with real data: they register sellers and place orders.

```bash
npm i playwright        # once, in any folder; then: npx playwright install chromium
# start Ordella against an empty test DB, e.g. on http://127.0.0.1:5102, with Ordella:TimeZone=Asia/Karachi
node e2e-d4.js http://127.0.0.1:5102 ./out ../../wwwroot/uploads
```
`e2e-d4.js`: 93 checks (4 sellers / 4 shops, onboarding, sections, uploads, isolation, guest cart and checkout, persistent history, tracking tokens, SignalR, statuses, calendar, cache, settings) plus screenshots in `./out`.

`calendar-timezone.js` runs after `e2e-d4.js`. It needs four extra orders inserted with SQL first (see TESTING_CHECKLIST.md §3); its base URL is hard-coded to `http://127.0.0.1:5102`.

`e2e-image-editor.js`: 22 checks for the photo editor (crop shape, zoom, drag, rotate/flip, filters, re-editing, saved image is
really 8:3 / square), the per-section font colours in Shop Settings (preview, validation, storefront colours, other sections
unchanged) and the new *How it works* cards. Optional third argument: a real photo to use instead of a generated one.
```bash
node e2e-image-editor.js http://127.0.0.1:5102 ./out-editor [photo.jpg]
```

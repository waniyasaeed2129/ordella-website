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

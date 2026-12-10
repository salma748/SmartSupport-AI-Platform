# Integration report

## Verification status
| Item | Status |
|---|---|
| First integration (auth, customer chat, dashboards) | Built and started on the owner's machine; DB created, seed ran, chat saved messages and reached Gemini (observed 503 "high demand" from Google, i.e. connection and key worked). |
| Everything added afterwards (agent reply/notes/customer lookup, admin article/AI/policy/refund management, customer refunds, hub fix, Gemini retry, demo seeder, tests, CI) | **Written but NOT compiled or run by the author** (no .NET SDK in the authoring sandbox). Frontend JS for these screens was exercised in headless Chromium against a mocked API only. Build and test before relying on it. |
| Unit tests (`tests/`) | Written, not executed. |

## Architecture
Frontend merged into `SmartSupport-AI.PL` (one site, same origin, no CORS). Thin JSON controllers in `Controllers/Api` call existing BLL services; where the BLL has no service (lists, counts, article/policy/AI-config writes) the generic repository is used.

## API (all under `/api`)
- `auth`: login, register, logout, me
- `customer`: profile, orders, conversations (+messages, send, close), tickets, articles, refunds (list, request)
- `agent`: profile, tickets (list, take, status, messages, reply, notes), customers
- `admin`: overview, categories, articles (+status), ai-configuration (get, update), policies (get, save), refunds (list, status), activity

## Behaviour worth knowing
- "Take" on a ticket assigns it, sets Open→In Progress **and sets `Conversation.AgentId`**. The backend never set that field; without it the AI keeps answering and the agent cannot reply. From then on the AI stays silent in that conversation.
- Customers see agent replies by polling every 8 s.
- Refund eligibility and status transitions are decided by `RefundService`; the UI only displays them. Admin approves/rejects; "Mark completed" is manual (no payment provider).
- Gemini calls retry up to 3 times on 429/5xx. After that the conversation is escalated to a human (existing behaviour).
- `ChatHub` now verifies the customer id against the signed-in user. The browser does not use the hub (HTTP endpoints are used).
- Sample articles/policies (`Seed:DemoData`) are **placeholders**; replace them in the admin dashboard.

## Still not implemented
1. Forgot password (needs an e-mail sender + reset endpoints).
2. Attachments (backend can store them; no download endpoint and no UI).
3. Editing the text of an existing article; deleting articles/categories.
4. User management (create/disable agents), agent availability toggle.
5. Order creation (no checkout in scope) — orders come from seed data or your own system.
6. Customer feedback/rating UI (table and admin average exist).
7. Per-ticket lookups are N+1 queries (fine for small data).
8. Login lockout is off (`lockoutOnFailure:false` in the existing service).
9. Production hosting / secrets store / HTTPS configuration.
10. Branding still says "NEXORA AI" in several views (from the supplied frontend).


## Update: e-commerce module
The support platform is now one part of an online store (Bayt El-Ateeq). See `docs/ECOMMERCE_REPORT.md`. The earlier gap "order creation" is closed; the other gaps listed above are unchanged.

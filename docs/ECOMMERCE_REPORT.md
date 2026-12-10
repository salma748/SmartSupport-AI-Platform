# E-commerce module - what was added, and what was (not) verified

## What the shop does
| Area | Where |
|---|---|
| Home, collections, search / sort / paging, product page | `HomeController`, `ShopController`, `Views/Home`, `Views/Shop` |
| Cart (kept in the session, works for guests) | `CartController`, `Infrastructure/CartSession.cs` |
| Checkout (signed-in customer, cash on delivery, Egyptian governorates, phone validation) | `CheckoutController`, `Views/Checkout` |
| My orders, order tracking page, cancel (Pending / Processing only; stock goes back) | `OrdersController`, `Views/Orders`, `Views/Shared/_Tracking.cshtml` |
| Track one of my orders by order number (signed-in customers, own orders only) | `Orders/Track` |
| Back office for the administrator (move an order to the next status with a location, edit price / stock / visibility) | `ManageController`, `Views/Manage` |
| Chat API for the chat bubble | `Controllers/Api/StoreChatApiController.cs` (`GET/POST /api/store-chat`, `POST /api/store-chat/new`), `wwwroot/js/store.js` |
| All shop logic (catalog, totals, order creation, stock, tracking events) | `BLL/Services/Classes/Store/StoreService.cs` |

## Order statuses and tracking
`Pending -> Processing -> Shipped -> Out for Delivery -> Delivered`, or `Cancelled`.
Every change adds an `OrderTrackingEvent` (title, Arabic location, time). The AI assistant's `check_order_status` tool
now also returns the latest tracking step, so the chat can answer "where is my order?" with the real location.
Refunds are still only possible for `Delivered` orders (existing SmartSupport rule).

## Database changes
New tables: `ProductCategories`, `Products`, `OrderItems`, `OrderTrackingEvents`.
New columns on `Orders`: `ShippingName`, `ShippingPhone`, `Governorate`, `City`, `ShippingAddress`, `PaymentMethod`,
`ShippingFee`, `EstimatedDelivery`. Migration: `20261208120000_AddStore` (hand-written, see below).

## Demo data (`Infrastructure/StoreSeeder.cs`)
* Always (when the shop is empty): 8 collections, 64 products with Arabic names, descriptions, materials and workshops.
* With `Seed:DemoData = true` and `Seed:DemoCustomerPassword`: ~120 Egyptian customers (Arabic names, Egyptian mobile numbers,
  e-mails like `mohamed.elsayed1@example.com`, all with the demo password), ~300 orders in every status with consistent tracking
  history and real governorates / districts, plus 7 orders (one per status) for the demo customer.
* With `Seed:DemoData = true`: English help articles and policies about shipping, cash on delivery, tracking, cancelling and
  caring for antiques, so the AI assistant can answer store questions.
* Existing rows are never modified. Old support-demo orders (`SS-100x`) get a simple tracking history.
* Product pictures are generated illustrations (`wwwroot/img/products/*.svg`), not photos: replace `ImageUrl` with real photos.

## Verification status (honest)
| Check | Result |
|---|---|
| C# build (`dotnet build`) | **Not run** - the environment that produced this code has no .NET SDK. Files were checked for balanced syntax only. Please build once; if the compiler reports anything, send me the message. |
| Unit tests (`StoreTests`: shipping fee, tracking steps, money format, tracking events) | Written, **not run** |
| EF migration | Hand-written together with the model snapshot, **not run**. Review with `dotnet ef migrations has-pending-model-changes --project src/SmartSupport-AI.DAL --startup-project src/SmartSupport-AI.PL` |
| Razor views | **Not compiled**; the CSS, layout and chat JS were checked in a headless browser on static copies of the markup with a mocked API (home page, tracking page, chat bubble, mobile width) |
| Seeder against SQL Server | **Not run** |
| Stock handling under simultaneous orders | Stock is checked and reduced in one save, but there is no row locking: two customers buying the last piece at the same moment could both succeed |

## If the migration does not apply
Delete `src/SmartSupport-AI.DAL/Migrations/20261208120000_AddStore.cs`, then run from the solution folder:
```bash
dotnet ef migrations add AddStore --project src/SmartSupport-AI.DAL --startup-project src/SmartSupport-AI.PL
```
EF regenerates the migration and the snapshot from the entity classes.

## Not included
Online payment, product images upload, product create/delete in the back office, e-mail / SMS notifications, customer reviews,
discount codes, Arabic (RTL) interface.

## Update: photos, one palette, order messages, motion

- **Real photos.** Put a photo in `src/SmartSupport-AI.PL/wwwroot/img/products/` named `<category>-<number>.jpg` (for example `brass-3.jpg`, `lamps-2.png`). On the next start the product uses it automatically (no database reset); without a photo it keeps its drawn `.svg`. Category tiles and the home page use `<category>-cover.jpg` when present. Included photos: brass-3 (silver teapot), decor-6 (red and gold piece), lamps-1/2/7 (lanterns), plus the three covers.
- **Upload from the browser.** `/Manage/Products` has a "New photo" column (JPG, PNG or WEBP, up to 5 MB). Uploads go to `wwwroot/img/products/uploads/` and are never replaced by the startup refresh.
- **One palette.** `wwwroot/css/theme.css` holds every colour; `store.css` and `styles.css` only use its variables. The old support pages were blue in places and are now beige and brown.
- **Assistant message after every order.** `StoreService` posts a message from the assistant into the customer's open chat (or starts one) with the items, shipping, total to pay and estimated delivery, and again whenever the status changes or the customer cancels. The chat bubble shows a gold dot for unread messages. If the message cannot be saved the order is still placed.
- **Motion.** Soft reveal on scroll, image zoom on cards, header shadow, cart badge bounce, chat panel pop-in, pulsing current step. `prefers-reduced-motion` switches all of it off.
- **Not verified by a compiler or browser run here:** the new C# (notification code, upload action, image refresh) and Razor edits; the CSS and chat script were checked on static fixtures.

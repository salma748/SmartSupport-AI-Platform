# SmartSupport AI — Simple Frontend

A small, responsive HTML/CSS/JavaScript prototype for the SmartSupport AI customer-support project.

## What is included
- `index.html`: role selection / preview landing page.
- `customer.html`: customer overview, demo chat, orders, tickets and help center.
- `agent.html`: agent queue and customer lookup preview.
- `admin.html`: admin overview, knowledge base, AI configuration, policies and activity log previews.
- `css/styles.css`: shared responsive design.
- `js/config.js`: backend URL and demo-mode switch.
- `js/api.js`: the only place where HTTP requests should be added.
- `js/app.js`: small UI interactions and demo navigation.

## Run locally
Open `index.html` in a browser. No build tools or package installation are required.

## Connect to ASP.NET Core later
1. Set `API_BASE_URL` in `js/config.js` to the backend API URL.
2. Confirm endpoint routes and request/response DTOs with the backend team.
3. Implement the real requests in `js/api.js`.
4. Set `USE_MOCK_DATA` to `false` only after the API is ready.
5. Add the authentication and antiforgery approach agreed with the ASP.NET Core backend.

Do not put passwords, API secrets, or private keys in frontend JavaScript.

## Important
This is a **frontend prototype**, not a connected application. Demo values are illustrative. Chat messages and button actions are not saved, and no real order, ticket, refund, or AI configuration is changed.

The pages are plain HTML and can be used as a visual prototype now. If the team keeps ASP.NET Core MVC, the page markup can later be moved into Razor Views / Layouts and the CSS/JS can be placed under `wwwroot`.

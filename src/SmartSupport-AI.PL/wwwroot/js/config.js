// Runtime configuration. window.APP_RUNTIME is written by Views/Shared/_Layout.cshtml.
(function () {
  const runtime = window.APP_RUNTIME || {};

  // Normalise role keys so the lookup in app.js (role.toUpperCase()) always matches.
  const pages = {};
  Object.keys(runtime.routes || {}).forEach(key => {
    pages[key.toUpperCase()] = runtime.routes[key];
  });

  window.APP_CONFIG = {
    API_BASE_URL: runtime.apiBaseUrl || "/api",
    SIGN_IN_URL: runtime.signInUrl || "/Account/SignIn",
    LOGIN_ENDPOINT: "/auth/login",
    REGISTER_ENDPOINT: "/auth/register",
    LOGOUT_ENDPOINT: "/auth/logout",
    PAGES: pages
  };
})();

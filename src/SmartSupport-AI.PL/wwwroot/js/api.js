// Thin fetch wrapper for the same-origin backend API.
// - Authentication is the HTTP-only cookie set by the server; it is sent automatically (credentials: same-origin)
//   and is never readable from JavaScript. No token is kept in localStorage / sessionStorage.
// - Unsafe requests carry the antiforgery token (from <meta name="csrf-token">) in the RequestVerificationToken header.
// - Every error is thrown as an Error whose .message is safe to show to the user; .status holds the HTTP status.
window.Api = (function () {

  function csrfToken() {
    const meta = document.querySelector('meta[name="csrf-token"]');
    return meta ? meta.content : "";
  }

  async function request(method, path, body) {
    const headers = { "Accept": "application/json" };
    const options = { method, credentials: "same-origin", headers };

    if (method !== "GET") {
      headers["RequestVerificationToken"] = csrfToken();
      if (body !== undefined) {
        headers["Content-Type"] = "application/json";
        options.body = JSON.stringify(body);
      }
    }

    let response;
    try {
      response = await fetch(`${window.APP_CONFIG.API_BASE_URL}${path}`, options);
    } catch {
      const error = new Error("Cannot reach the server. Check your connection and try again.");
      error.status = 0;
      throw error;
    }

    let result = {};
    try { result = await response.json(); } catch { /* empty or non-JSON body */ }

    if (!response.ok) {
      // A signed-out or expired session on a protected page: go back to sign in.
      if (response.status === 401 && !path.startsWith(window.APP_CONFIG.LOGIN_ENDPOINT)) {
        window.location.href = window.APP_CONFIG.SIGN_IN_URL;
      }
      const error = new Error(
        result.message ||
        (result.errors && result.errors[0]) ||
        result.title ||
        (response.status === 403 ? "You do not have permission to do that." : `Request failed (${response.status}).`)
      );
      error.status = response.status;
      error.errors = result.errors || [];
      throw error;
    }

    return result;
  }

  return {
    get: path => request("GET", path),
    post: (path, body) => request("POST", path, body === undefined ? {} : body)
  };
})();

// Store pages: sign-out link and the chat bubble (talks to /api/store-chat).
(function () {
  "use strict";

  // ---- Sign out (used by the header link on every store page)
  document.querySelectorAll("[data-logout]").forEach(link => {
    link.addEventListener("click", async event => {
      event.preventDefault();
      try { await Api.post(window.APP_CONFIG.LOGOUT_ENDPOINT); } catch (e) { console.error(e); }
      window.location.href = "/";
    });
  });

  // ---- Soft reveal of cards and panels while scrolling, and a shadow under the header
  const header = document.querySelector(".site-header");
  if (header) {
    const onScroll = () => header.classList.toggle("scrolled", window.scrollY > 8);
    window.addEventListener("scroll", onScroll, { passive: true });
    onScroll();
  }
  if ("IntersectionObserver" in window && !window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
    const io = new IntersectionObserver(entries => {
      entries.forEach(e => { if (e.isIntersecting) { e.target.classList.add("in"); io.unobserve(e.target); } });
    }, { threshold: 0.08 });
    document.querySelectorAll(".card, .tile, .perks > *, .panel:not([data-no-reveal]), .order-card").forEach((el, i) => {
      el.classList.add("reveal");
      el.style.transitionDelay = (i % 4) * 70 + "ms";
      io.observe(el);
    });
  }

  // ---- Cart badge bounce right after something was added
  const badge = document.querySelector(".cart-count");
  try {
    if (badge) {
      const before = Number(sessionStorage.getItem("bayt.cart")) || 0;
      const now = Number(badge.textContent) || 0;
      if (now > before) badge.classList.add("bump");
      sessionStorage.setItem("bayt.cart", String(now));
    } else {
      sessionStorage.removeItem("bayt.cart");
    }
  } catch (e) { /* storage may be blocked, the bounce is optional */ }

  // ---- Chat bubble
  const widget = document.getElementById("chat-widget");
  if (!widget || widget.hidden) return;

  const panel = document.getElementById("chat-panel");
  const fab = document.getElementById("chat-fab");
  const box = document.getElementById("chat-messages");
  const form = document.getElementById("chat-form");
  const input = document.getElementById("chat-input");
  const suggestions = document.getElementById("chat-suggestions");
  const signedIn = widget.dataset.signedIn === "true";
  const GREETING = "Marhaba! I'm the Bayt El-Ateeq assistant. Ask me about our pieces, delivery fees, or where your order is (just send the order number, e.g. BA-100001).";

  let loaded = false;
  let sending = false;
  let lastCount = -1;
  let pollTimer = null;
  const SEEN_KEY = "bayt.chat.seen";

  // Remember the newest message the customer has seen, so a new one (for example the order confirmation) shows a dot.
  function newestId(list) { return list.length ? list[list.length - 1].messageId || 0 : 0; }
  function markSeen(list) {
    fab.classList.remove("has-new");
    try { localStorage.setItem(SEEN_KEY, String(newestId(list))); } catch (e) { /* optional */ }
  }
  async function checkUnread() {
    if (!signedIn) return;
    try {
      const data = await Api.get("/store-chat");
      const list = data.messages || [];
      const last = list.length ? list[list.length - 1] : null;
      let seen = 0;
      try { seen = Number(localStorage.getItem(SEEN_KEY)) || 0; } catch (e) { /* optional */ }
      if (last && last.senderType !== "Customer" && (last.messageId || 0) > seen && panel.hidden) {
        fab.classList.add("has-new");
      }
    } catch (e) { /* the dot is optional */ }
  }

  function addBubble(kind, text, who) {
    const el = document.createElement("div");
    el.className = "bubble " + kind;
    if (who) { const w = document.createElement("span"); w.className = "who"; w.textContent = who; el.appendChild(w); }
    el.appendChild(document.createTextNode(text));
    el.setAttribute("dir", "auto");
    box.appendChild(el);
    box.scrollTop = box.scrollHeight;
    return el;
  }

  function renderHistory(messages) {
    box.innerHTML = "";
    addBubble("bot", GREETING);
    messages.forEach(m => {
      if (m.senderType === "Customer") addBubble("me", m.content);
      else if (m.senderType === "Agent") addBubble("agent", m.content, "Support team");
      else addBubble("bot", m.content);
    });
    lastCount = messages.length;
    suggestions.hidden = messages.length > 0;
    if (!panel.hidden) markSeen(messages);
  }

  async function loadHistory() {
    if (!signedIn) {
      box.innerHTML = "";
      addBubble("bot", "Please sign in to chat with our assistant and track your orders.");
      const link = document.createElement("a");
      link.className = "btn btn-small";
      link.href = widget.dataset.signInUrl;
      link.textContent = "Sign in";
      link.style.alignSelf = "flex-start";
      box.appendChild(link);
      form.hidden = true; suggestions.hidden = true;
      return;
    }
    try {
      const data = await Api.get("/store-chat");
      renderHistory(data.messages || []);
      loaded = true;
    } catch (e) {
      addBubble("bot", "I could not load your conversation: " + e.message);
    }
  }

  // A human agent may answer after the AI hands the chat over, so look for new messages while the panel is open.
  function startPolling() {
    stopPolling();
    if (!signedIn) return;
    pollTimer = setInterval(async () => {
      if (sending || panel.hidden) return;
      try {
        const data = await Api.get("/store-chat");
        const list = data.messages || [];
        if (list.length !== lastCount) renderHistory(list);
      } catch { /* ignore, try again later */ }
    }, 8000);
  }
  function stopPolling() { if (pollTimer) clearInterval(pollTimer); pollTimer = null; }

  async function send(text) {
    text = (text || "").trim();
    if (!text || sending) return;
    sending = true;
    suggestions.hidden = true;
    addBubble("me", text);
    input.value = "";
    const typing = addBubble("bot typing", "typing...");
    form.querySelector("button").disabled = true;

    try {
      const result = await Api.post("/store-chat", { content: text });
      typing.remove();
      lastCount = -1; // force a refresh on the next poll
      if (result.reply) {
        addBubble("bot", result.reply.content);
      } else if (result.aiUnavailable) {
        addBubble("bot", "Sorry, I could not answer right now. Our team has been notified and will reply here.");
      } else {
        addBubble("agent", "A member of our team is handling your conversation and will reply here soon.", "Support team");
      }
      if (result.ticketId) addBubble("bot", "I opened support ticket #" + result.ticketId + " for you. You can follow it in the Support centre.");
    } catch (e) {
      typing.remove();
      addBubble("bot", e.message || "Something went wrong. Please try again.");
    } finally {
      sending = false;
      form.querySelector("button").disabled = false;
      input.focus();
    }
  }

  function open() {
    panel.hidden = false;
    fab.hidden = true;
    loadHistory();
    startPolling();
    input.focus();
  }
  function close() { panel.hidden = true; fab.hidden = false; stopPolling(); }

  checkUnread();
  fab.addEventListener("click", open);
  document.getElementById("chat-close").addEventListener("click", close);
  form.addEventListener("submit", e => { e.preventDefault(); send(input.value); });
  suggestions.querySelectorAll("button").forEach(b => b.addEventListener("click", () => send(b.textContent)));
  document.getElementById("chat-new").addEventListener("click", async () => {
    if (!signedIn) return;
    try { await Api.post("/store-chat/new"); } catch (e) { console.error(e); }
    renderHistory([]);
  });
})();

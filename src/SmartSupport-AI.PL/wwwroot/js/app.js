document.addEventListener("DOMContentLoaded", () => {

  // =====================================
  // 1. SECTION NAVIGATION
  // =====================================

  const sections = document.querySelectorAll(".page-section");
  const navLinks = document.querySelectorAll("[data-section]");

  function showSection(id) {

    sections.forEach(section => {
      section.classList.toggle("active", section.id === id);
    });

    navLinks.forEach(link => {
      link.classList.toggle("active", link.dataset.section === id);
    });

    if (id) {
      history.replaceState(null, "", `#${id}`);
    }
  }

  navLinks.forEach(link => {

    link.addEventListener("click", event => {

      const id = link.dataset.section;

      if (!id) return;

      event.preventDefault();
      showSection(id);

    });

  });

  document.querySelectorAll("[data-open-section]").forEach(button => {

    button.addEventListener("click", () => {
      showSection(button.dataset.openSection);
    });

  });

  const initialSection = location.hash.slice(1);

  if (initialSection && document.getElementById(initialSection)) {
    showSection(initialSection);
  }


  // =====================================
  // 3. TICKET SEARCH
  // =====================================

  const ticketSearch = document.getElementById("ticket-search");

  if (ticketSearch) {

    ticketSearch.addEventListener("input", () => {

      document.querySelectorAll("#ticket-table tbody tr").forEach(row => {

        row.hidden = !row.textContent
          .toLowerCase()
          .includes(ticketSearch.value.toLowerCase());

      });

    });

  }


  // =====================================
  // 4. ARTICLE SEARCH
  // =====================================

  const articleSearch = document.getElementById("article-search");

  if (articleSearch) {

    articleSearch.addEventListener("input", () => {

      document.querySelectorAll("#article-grid .article-card").forEach(card => {

        card.hidden = !card.textContent
          .toLowerCase()
          .includes(articleSearch.value.toLowerCase());

      });

    });

  }


  // =====================================
  // NOTIFICATIONS (data-toast buttons)
  // =====================================

  document.querySelectorAll("[data-toast]").forEach(button => {
    button.addEventListener("click", () => showToast(button.dataset.toast));
  });

  // =====================================
  // SHARED HELPERS
  // =====================================

  const $ = id => document.getElementById(id);

  function esc(value) {
    const div = document.createElement("div");
    div.textContent = value == null ? "" : String(value);
    return div.innerHTML;
  }

  // The server sends UTC; values without a zone suffix are treated as UTC.
  function parseUtc(value) {
    if (!value) return null;
    const text = String(value);
    return new Date(/[zZ]|[+-]\d\d:\d\d$/.test(text) ? text : text + "Z");
  }
  function fmtDate(value) {
    const d = parseUtc(value);
    return d ? d.toLocaleDateString(undefined, { day: "2-digit", month: "short", year: "numeric" }) : "";
  }
  function fmtDateTime(value) {
    const d = parseUtc(value);
    return d ? d.toLocaleString(undefined, { day: "2-digit", month: "short", hour: "2-digit", minute: "2-digit" }) : "";
  }
  function fmtMoney(value) {
    return Number(value || 0).toLocaleString(undefined, { style: "currency", currency: "USD" });
  }
  function setHtml(id, html) { const el = $(id); if (el) el.innerHTML = html; }
  function showError(id, error, fallback) {
    setHtml(id, `<p class="empty-state">${esc((error && error.message) || fallback)}</p>`);
  }
  function statusClass(status) {
    switch (String(status).toLowerCase()) {
      case "open": case "active": case "pending": case "processing": return "status-open";
      case "out for delivery": return "status-shipped";
      case "in progress": return "status-pending";
      case "shipped": return "status-shipped";
      case "refunded": return "status-refunded";
      case "resolved": case "closed": case "delivered": case "published": case "completed": return "status-done";
      default: return "status-pending";
    }
  }
  function initials(name) {
    const parts = String(name || "").trim().split(/\s+/).filter(Boolean);
    return (parts.length ? parts[0][0] : "?").toUpperCase();
  }

  // =====================================
  // SIGN OUT (all dashboards)
  // =====================================

  document.querySelectorAll("[data-logout]").forEach(link => {
    link.addEventListener("click", async event => {
      event.preventDefault();
      try {
        await Api.post(window.APP_CONFIG.LOGOUT_ENDPOINT);
      } catch (error) {
        console.error("Sign out error:", error);
      }
      window.location.href = window.APP_CONFIG.SIGN_IN_URL;
    });
  });

  const passwordForm = document.querySelector("[data-password-toggle]")?.form;
  passwordForm?.addEventListener("click", event => {
    const toggle = event.target.closest("[data-password-toggle]");
    if (!toggle) return;

    const input = $(toggle.getAttribute("aria-controls"));
    const show = input.type === "password";
    input.type = show ? "text" : "password";
    toggle.toggleAttribute("data-password-visible", show);
    toggle.setAttribute("aria-label", `${show ? "Hide" : "Show"} ${toggle.dataset.passwordToggle}`);
  });

  // =====================================
  // SIGN IN
  // =====================================

  const signinForm = $("signin-form");

  if (signinForm) {
    const errorMessage = $("error");
    const submitButton = signinForm.querySelector('button[type="submit"]');

    signinForm.addEventListener("submit", async event => {
      event.preventDefault();
      errorMessage.textContent = "";

      const email = $("email").value.trim();
      const password = $("password").value;
      const rememberMe = signinForm.querySelector('[name="rememberMe"]').checked;

      if (!email || !password) {
        errorMessage.textContent = "Please enter your email and password.";
        return;
      }

      const originalButtonText = submitButton.innerHTML;
      submitButton.disabled = true;
      submitButton.textContent = "Signing in...";
      let redirecting = false;

      try {
        const result = await Api.post(window.APP_CONFIG.LOGIN_ENDPOINT, { email, password, rememberMe });
        const role = String((result.user && result.user.role) || "").trim().toUpperCase();
        let destination = window.APP_CONFIG.PAGES[role];

        // Sent here from a protected store page (e.g. checkout)? Go back there after signing in.
        const returnUrl = new URLSearchParams(window.location.search).get("ReturnUrl");
        if (role === "CUSTOMER" && returnUrl && returnUrl.startsWith("/") && !returnUrl.startsWith("//")) {
          destination = returnUrl;
        }

        if (!destination) {
          throw new Error("The server returned an invalid account role.");
        }

        redirecting = true;
        window.location.href = destination;
      } catch (error) {
        errorMessage.textContent = error.message || "Unable to sign in. Please try again.";
      } finally {
        if (!redirecting) {
          submitButton.disabled = false;
          submitButton.innerHTML = originalButtonText;
        }
      }
    });
  }

  // =====================================
  // SIGN UP
  // =====================================

  const signupForm = $("signup-form");

  if (signupForm) {
    const errorMessage = $("error");
    const successMessage = $("success");
    const submitButton = signupForm.querySelector('button[type="submit"]');
    const languages = { en: "English", ar: "Arabic" };

    signupForm.addEventListener("submit", async event => {
      event.preventDefault();
      errorMessage.textContent = "";
      successMessage.textContent = "";

      const password = $("password").value;
      const confirmPassword = $("confirm_password").value;

      if (password !== confirmPassword) {
        errorMessage.textContent = "Passwords do not match.";
        return;
      }

      const originalButtonText = submitButton.innerHTML;
      submitButton.disabled = true;
      submitButton.textContent = "Creating account...";
      let done = false;

      try {
        await Api.post(window.APP_CONFIG.REGISTER_ENDPOINT, {
          fullName: $("full_name").value.trim(),
          email: $("email").value.trim(),
          phoneNumber: $("phone").value.trim(),
          preferredLanguage: languages[$("preferred_language").value] || "English",
          password,
          confirmPassword
        });
        done = true;
        successMessage.textContent = "Account created. Redirecting to sign in...";
        setTimeout(() => { window.location.href = window.APP_CONFIG.SIGN_IN_URL; }, 1200);
      } catch (error) {
        const details = (error.errors && error.errors.length > 1) ? error.errors.join(" ") : error.message;
        errorMessage.textContent = details || "Unable to create the account. Please try again.";
      } finally {
        if (!done) {
          submitButton.disabled = false;
          submitButton.innerHTML = originalButtonText;
        }
      }
    });
  }

  // =====================================
  // FORGOT PASSWORD (no backend support)
  // =====================================
  // The backend has no password-reset endpoint and no email sender, so nothing is sent.

  const forgotForm = $("forgot-form");

  if (forgotForm) {
    forgotForm.addEventListener("submit", event => {
      event.preventDefault();
      $("success").textContent = "";
      $("error").textContent = "Password recovery is not available yet. Please contact an administrator to reset your password.";
    });
  }

  // =====================================
  // CUSTOMER PORTAL
  // =====================================

  if (document.body.dataset.page === "customer") initCustomer();

  function initCustomer() {
    let conversations = [];
    let currentId = null;

    const messagesEl = $("messages");
    const input = $("message-input");
    const sendButton = $("chat-form").querySelector("button[type=submit]");

    function setComposer(enabled) {
      input.disabled = !enabled;
      sendButton.disabled = !enabled;
    }

    function convTitle(c) {
  const index = conversations.findIndex(item => item.conversationId === c.conversationId);
  const number = index >= 0 ? conversations.length - index : c.conversationId;

  return c.summary
    ? `Conversation #${number} — ${c.summary}`
    : `Conversation #${number}`;
}
    function isActive(c) { return String(c.status).toLowerCase() !== "closed"; }

    function renderConversationLists() {
      const active = conversations.filter(isActive).length;
      $("chat-active-count").textContent = `${active} active`;
      const navCount = $("nav-chat-count");
      navCount.textContent = active;
      navCount.hidden = active === 0;

      setHtml("chat-list", conversations.length ? conversations.map(c =>
        `<button type="button" class="chat-list-item${c.conversationId === currentId ? " selected" : ""}" data-conversation="${c.conversationId}">
          <div class="chat-avatar ai-avatar">✦</div>
          <span class="row-main"><strong>${esc(convTitle(c))}</strong><small class="muted">${esc(fmtDateTime(c.startedAt))} · ${esc(c.status)}</small></span>
        </button>`).join("") : '<p class="empty-state">No conversations yet.</p>');

      setHtml("recent-conversations", conversations.length ? conversations.slice(0, 3).map(c =>
        `<div class="conversation-row"><div class="chat-avatar ai-avatar">✦</div>
          <div class="row-main"><strong>${esc(convTitle(c))}</strong><small class="muted">${esc(fmtDateTime(c.startedAt))}</small></div></div>`).join("")
        : '<p class="empty-state">No conversations yet. Start one to get help.</p>');

      $("stat-open").textContent = active;
      $("stat-resolved").textContent = conversations.length - active;
    }

    function messageHtml(m) {
      const own = m.senderType === "Customer";
      const label = m.senderType === "Agent" ? "<strong>Support agent</strong><br>" : "";
      return `<div class="message ${own ? "user-message" : "assistant-message"}">${label}${esc(m.content)}<small>${esc(fmtDateTime(m.sentAt))}</small></div>`;
    }

    function appendMessage(m) {
      const empty = messagesEl.querySelector(".empty-state");
      if (empty) empty.remove();
      messagesEl.insertAdjacentHTML("beforeend", messageHtml(m));
      messagesEl.scrollTop = messagesEl.scrollHeight;
    }

    async function openConversation(id) {
      currentId = id;
      const conversation = conversations.find(c => c.conversationId === id);
      $("chat-title").textContent = conversation ? convTitle(conversation) : "Conversation";
      $("chat-subtitle").textContent = conversation && !isActive(conversation) ? "● Conversation ended" : "● Online";
      $("close-conversation").hidden = !(conversation && isActive(conversation));
      setComposer(!!conversation && isActive(conversation));
      renderConversationLists();
      messagesEl.innerHTML = '<p class="empty-state">Loading…</p>';
      try {
        const messages = await Api.get(`/customer/conversations/${id}/messages`);
        messagesEl.innerHTML = messages.length ? messages.map(messageHtml).join("") : '<p class="empty-state">Say hello to get started.</p>';
        messagesEl.scrollTop = messagesEl.scrollHeight;
      } catch (error) {
        showError("messages", error, "Could not load messages.");
      }
    }

    async function loadConversations() {
      try {
        conversations = await Api.get("/customer/conversations");
        renderConversationLists();
      } catch (error) {
        showError("chat-list", error, "Could not load conversations.");
        showError("recent-conversations", error, "Could not load conversations.");
      }
    }

    $("chat-list").addEventListener("click", event => {
      const item = event.target.closest("[data-conversation]");
      if (item) openConversation(Number(item.dataset.conversation));
    });

    $("new-conversation").addEventListener("click", async event => {
      const button = event.currentTarget;
      button.disabled = true;
      try {
        const created = await Api.post("/customer/conversations");
        conversations.unshift(created);
        await openConversation(created.conversationId);
        input.focus();
      } catch (error) {
        showToast(error.message);
      } finally {
        button.disabled = false;
      }
    });

    $("close-conversation").addEventListener("click", async () => {
      if (currentId == null) return;
      try {
        await Api.post(`/customer/conversations/${currentId}/close`);
        await loadConversations();
        await openConversation(currentId);
      } catch (error) {
        showToast(error.message);
      }
    });

    $("chat-form").addEventListener("submit", async event => {
      event.preventDefault();
      const text = input.value.trim();
      if (!text || currentId == null) return;

      setComposer(false);
      try {
        const result = await Api.post(`/customer/conversations/${currentId}/messages`, { content: text });
        input.value = "";
        appendMessage(result.message);
        if (result.reply) appendMessage(result.reply);
        if (result.aiUnavailable) showToast("Your message was sent, but the assistant could not reply right now.");
        else if (result.ticketId) showToast("Your request was passed to a human agent.");
        if (result.ticketId) loadTickets();
      } catch (error) {
        showToast(error.message);
      } finally {
        setComposer(true);
        input.focus();
      }
    });

    async function loadProfile() {
      try {
        const profile = await Api.get("/customer/profile");
        const first = String(profile.fullName || "").split(" ")[0];
        $("greeting").textContent = first ? `Welcome, ${first}` : "Welcome";
        $("user-avatar").textContent = initials(profile.fullName);
      } catch (error) { /* greeting stays generic */ }
    }

    async function loadOrders() {
      try {
        const orders = await Api.get("/customer/orders");
        $("stat-orders").textContent = orders.length;

        $("orders-body").innerHTML = orders.length ? orders.map(o =>
          `<tr><td><strong>#${esc(o.orderNumber)}</strong></td><td>${esc(fmtDate(o.placedAt))}</td><td>${esc(fmtMoney(o.totalAmount))}</td>
            <td><span class="status ${statusClass(o.orderStatus)}">${esc(o.orderStatus)}</span></td><td><a class="text-button" href="/Orders/Details?orderNumber=${encodeURIComponent(o.orderNumber)}">Track</a> ${o.orderStatus === "Delivered" ? `<button class="text-button" type="button" data-refund="${esc(o.orderNumber)}" data-amount="${esc(o.totalAmount)}">Request refund</button>` : ""}</td></tr>`).join("")
          : '<tr><td colspan="5"><p class="empty-state">You have no orders yet.</p></td></tr>';

        setHtml("recent-order", orders.length ? (o => `<div class="order-line"><strong>#${esc(o.orderNumber)}</strong>
          <span class="muted">${esc(fmtDate(o.placedAt))}</span><span class="status ${statusClass(o.orderStatus)}">${esc(o.orderStatus)}</span>
          <span class="price">${esc(fmtMoney(o.totalAmount))}</span></div>`)(orders[0]) : '<p class="empty-state">No orders yet.</p>');
      } catch (error) {
        $("stat-orders").textContent = "–";
        $("orders-body").innerHTML = `<tr><td colspan="5"><p class="empty-state">${esc(error.message)}</p></td></tr>`;
        showError("recent-order", error, "Could not load orders.");
      }
    }

    async function loadTickets() {
      try {
        const tickets = await Api.get("/customer/tickets");
        setHtml("tickets-list", tickets.length ? tickets.map(t =>
          `<div class="ticket-card"><div><strong>${esc(t.escalationReason || t.convSummary || "Support request")}</strong>
            <p class="muted">Ticket #${esc(t.ticketId)} · ${esc(fmtDate(t.createdAt))}</p></div>
            <span class="status ${statusClass(t.status)}">${esc(t.status)}</span></div>`).join("")
          : '<p class="empty-state">You have no support tickets.</p>');
      } catch (error) {
        showError("tickets-list", error, "Could not load tickets.");
      }
    }

    async function loadArticles() {
      const grid = $("article-grid");
      try {
        const articles = await Api.get("/customer/articles");
        grid.innerHTML = articles.length ? articles.map(a =>
          `<article class="panel article-card"><span class="tile-icon blue">◇</span><h3>${esc(a.title)}</h3>
            <p class="muted">Updated ${esc(fmtDate(a.updatedAt))}</p>
            <button class="text-button" type="button" data-article="${a.articleId}">Read article →</button></article>`).join("")
          : '<p class="empty-state">No help articles have been published yet.</p>';
      } catch (error) {
        grid.innerHTML = `<p class="empty-state">${esc(error.message)}</p>`;
      }
    }

    $("article-grid").addEventListener("click", async event => {
      const button = event.target.closest("[data-article]");
      if (!button) return;
      try {
        const article = await Api.get(`/customer/articles/${button.dataset.article}`);
        $("article-title").textContent = article.title;
        $("article-content").textContent = article.content;
        $("article-detail").hidden = false;
        $("article-grid").hidden = true;
      } catch (error) {
        showToast(error.message);
      }
    });

    $("article-back").addEventListener("click", () => {
      $("article-detail").hidden = true;
      $("article-grid").hidden = false;
    });

    // ---- Refunds ----
    async function loadRefunds() {
      try {
        const refunds = await Api.get("/customer/refunds");
        setHtml("refunds-list", refunds.length ? refunds.map(r =>
          `<div class="ticket-card"><div><strong>Order #${esc(r.orderNumber)} · ${esc(fmtMoney(r.amount))}</strong>
            <p class="muted">${esc(r.reason)} · ${esc(fmtDate(r.initiatedAt))}</p></div>
            <span class="status ${statusClass(r.status)}">${esc(r.status)}</span></div>`).join("")
          : '<p class="empty-state">You have not requested any refunds.</p>');
      } catch (error) {
        showError("refunds-list", error, "Could not load refunds.");
      }
    }

    $("orders-body").addEventListener("click", event => {
      const button = event.target.closest("[data-refund]");
      if (!button) return;
      $("refund-order").value = button.dataset.refund;
      $("refund-amount").value = button.dataset.amount;
      $("refund-reason").value = "";
      $("refund-error").textContent = "";
      $("refund-panel").hidden = false;
      $("refund-reason").focus();
    });

    $("refund-cancel").addEventListener("click", () => { $("refund-panel").hidden = true; });

    $("refund-form").addEventListener("submit", async event => {
      event.preventDefault();
      $("refund-error").textContent = "";
      const submit = event.currentTarget.querySelector("button[type=submit]");
      submit.disabled = true;
      try {
        // Refund requests belong to a conversation: use the open one, or start one.
        let conversation = conversations.find(isActive);
        if (!conversation) {
          conversation = await Api.post("/customer/conversations");
          conversations.unshift(conversation);
          renderConversationLists();
        }
        await Api.post("/customer/refunds", {
          orderNumber: $("refund-order").value,
          conversationId: conversation.conversationId,
          amount: Number($("refund-amount").value),
          reason: $("refund-reason").value.trim()
        });
        $("refund-panel").hidden = true;
        showToast("Refund request sent.");
        loadRefunds();
      } catch (error) {
        $("refund-error").textContent = error.message;
      } finally {
        submit.disabled = false;
      }
    });

    // ---- Pick up replies from a human agent ----
    setInterval(async () => {
      if (currentId == null || document.hidden) return;
      const conversation = conversations.find(c => c.conversationId === currentId);
      if (!conversation || !isActive(conversation)) return;
      try {
        const messages = await Api.get(`/customer/conversations/${currentId}/messages`);
        if (messages.length !== messagesEl.querySelectorAll(".message").length) {
          messagesEl.innerHTML = messages.map(messageHtml).join("");
          messagesEl.scrollTop = messagesEl.scrollHeight;
        }
      } catch (error) { /* try again on the next tick */ }
    }, 8000);

    setComposer(false);
    loadProfile();
    loadRefunds();
    loadConversations();
    loadOrders();
    loadTickets();
    loadArticles();
  }

  // =====================================
  // AGENT WORKSPACE
  // =====================================

  if (document.body.dataset.page === "agent") initAgent();

  function initAgent() {
    const closedStates = ["resolved", "closed"];
    const isDone = t => closedStates.includes(String(t.status).toLowerCase());
    let ticketsById = {};
    let openTicketId = null;

    function actionFor(t) {
      const status = String(t.status).toLowerCase();
      if (!t.assignedAgentId && status === "open") return { label: "Take →", action: "take" };
      if (t.assignedToMe && status === "in progress") return { label: "Resolve →", action: "Resolved" };
      if (t.assignedToMe && status === "resolved") return { label: "Close →", action: "Closed" };
      return null;
    }

    function rowHtml(t) {
      const act = actionFor(t);
      return `<tr><td><strong>${esc(t.customerName)}</strong></td>
        <td>${esc(t.escalationReason || t.convSummary || "Ticket #" + t.ticketId)}</td>
        <td><span class="priority ${esc(String(t.priority).toLowerCase())}">${esc(t.priority)}</span></td>
        <td><span class="status ${statusClass(t.status)}">${esc(t.status)}</span></td>
        <td>${esc(fmtDateTime(t.createdAt))}</td>
        <td><button class="text-button" type="button" data-view="${t.ticketId}">View</button> ${act ? `<button class="text-button" type="button" data-ticket="${t.ticketId}" data-action="${act.action}">${act.label}</button>`
          : `<span class="muted">${t.assignedToMe ? "Yours" : (t.assignedAgentId ? "Assigned" : "")}</span>`}</td></tr>`;
    }

    async function load() {
      try {
        const data = await Api.get("/agent/tickets");
        const tickets = data.tickets;
        ticketsById = {};
        tickets.forEach(t => { ticketsById[t.ticketId] = t; });
        const mine = tickets.filter(t => t.assignedToMe);

        $("stat-open").textContent = tickets.filter(t => !isDone(t)).length;
        $("stat-mine").textContent = mine.filter(t => !isDone(t)).length;
        $("stat-resolved").textContent = mine.filter(isDone).length;

        $("ticket-body").innerHTML = tickets.length ? tickets.map(rowHtml).join("")
          : '<tr><td colspan="6"><p class="empty-state">No tickets yet.</p></td></tr>';
        $("assigned-body").innerHTML = mine.length ? mine.map(rowHtml).join("")
          : '<tr><td colspan="6"><p class="empty-state">No tickets are assigned to you.</p></td></tr>';
      } catch (error) {
        const row = `<tr><td colspan="6"><p class="empty-state">${esc(error.message)}</p></td></tr>`;
        $("ticket-body").innerHTML = row;
        $("assigned-body").innerHTML = row;
      }
    }

    document.addEventListener("click", async event => {
      const button = event.target.closest("[data-ticket]");
      if (!button) return;
      button.disabled = true;
      try {
        const id = button.dataset.ticket;
        if (button.dataset.action === "take") {
          await Api.post(`/agent/tickets/${id}/take`);
          showToast("Ticket assigned to you.");
        } else {
          await Api.post(`/agent/tickets/${id}/status`, { newStatus: button.dataset.action });
          showToast(`Ticket marked ${button.dataset.action.toLowerCase()}.`);
        }
        await load();
      } catch (error) {
        showToast(error.message);
        button.disabled = false;
      }
    });


    // ---- Ticket detail: conversation, reply, internal notes ----
    function bubble(m) {
      const own = m.senderType === "Customer";
      const who = m.senderType === "Agent" ? "<strong>Agent</strong><br>" : (m.senderType === "AI" ? "<strong>AI</strong><br>" : "");
      return `<div class="message ${own ? "user-message" : "assistant-message"}">${who}${esc(m.content)}<small>${esc(fmtDateTime(m.sentAt))}</small></div>`;
    }

    async function loadTicketMessages() {
      try {
        const messages = await Api.get(`/agent/tickets/${openTicketId}/messages`);
        setHtml("t-messages", messages.length ? messages.map(bubble).join("") : '<p class="empty-state">No messages.</p>');
        $("t-messages").scrollTop = $("t-messages").scrollHeight;
      } catch (error) { showError("t-messages", error, "Could not load the conversation."); }
    }

    async function loadTicketNotes() {
      try {
        const notes = await Api.get(`/agent/tickets/${openTicketId}/notes`);
        setHtml("t-notes", notes.length ? notes.map(n =>
          `<div class="conversation-row"><div class="row-main"><strong>${esc(n.content)}</strong><small class="muted">${esc(fmtDateTime(n.createdAt))}</small></div></div>`).join("")
          : '<p class="empty-state">No notes yet.</p>');
      } catch (error) { showError("t-notes", error, "Could not load notes."); }
    }

    function openTicket(id) {
      const t = ticketsById[id];
      if (!t) return;
      openTicketId = id;
      $("t-title").textContent = t.escalationReason || t.convSummary || `Ticket #${t.ticketId}`;
      $("t-meta").textContent = `${t.customerName} · ${t.priority} priority · ${t.status}`;
      $("t-reply-form").hidden = !t.assignedToMe;
      $("t-reply-note").textContent = t.assignedToMe ? "" : "Take this ticket to reply to the customer.";
      showSection("ticket");
      loadTicketMessages();
      loadTicketNotes();
    }

    document.addEventListener("click", event => {
      const view = event.target.closest("[data-view]");
      if (view) openTicket(Number(view.dataset.view));
    });

    $("t-back").addEventListener("click", () => showSection("queue"));

    $("t-reply-form").addEventListener("submit", async event => {
      event.preventDefault();
      const input = $("t-reply");
      const submit = event.currentTarget.querySelector("button[type=submit]");
      submit.disabled = true;
      try {
        await Api.post(`/agent/tickets/${openTicketId}/reply`, { content: input.value.trim() });
        input.value = "";
        await loadTicketMessages();
      } catch (error) { showToast(error.message); }
      finally { submit.disabled = false; }
    });

    $("t-note-form").addEventListener("submit", async event => {
      event.preventDefault();
      const input = $("t-note");
      try {
        await Api.post(`/agent/tickets/${openTicketId}/notes`, { content: input.value.trim() });
        input.value = "";
        await loadTicketNotes();
      } catch (error) { showToast(error.message); }
    });

    // ---- Customer lookup ----
    let customerTimer = null;
    async function searchCustomers() {
      const q = $("customer-search").value.trim();
      try {
        const rows = await Api.get(`/agent/customers?q=${encodeURIComponent(q)}`);
        setHtml("customer-results", rows.length
          ? `<div class="table-wrap"><table><thead><tr><th>NAME</th><th>EMAIL</th><th>PHONE</th><th>JOINED</th></tr></thead><tbody>${
              rows.map(r => `<tr><td><strong>${esc(r.fullName)}</strong></td><td>${esc(r.email)}</td><td>${esc(r.phoneNumber || "")}</td><td>${esc(fmtDate(r.createdAt))}</td></tr>`).join("")}</tbody></table></div>`
          : '<p class="empty-state">No customers match your search.</p>');
      } catch (error) { showError("customer-results", error, "Could not search customers."); }
    }
    $("customer-search").addEventListener("input", () => {
      clearTimeout(customerTimer);
      customerTimer = setTimeout(searchCustomers, 300);
    });
    searchCustomers();

    (async () => {
      try {
        const profile = await Api.get("/agent/profile");
        const first = String(profile.fullName || "").split(" ")[0];
        $("greeting").textContent = first ? `Welcome back, ${first}` : "Welcome back";
        $("user-avatar").textContent = initials(profile.fullName);
        $("agent-availability").textContent = `● ${profile.availability}`;
      } catch (error) { /* keep generic heading */ }
    })();

    load();
  }

  // =====================================
  // ADMIN DASHBOARD (read-only)
  // =====================================

  if (document.body.dataset.page === "admin") initAdmin();

  function initAdmin() {
    const list = (rows, cols) => rows.length
      ? `<div class="table-wrap"><table><thead><tr>${cols.map(c => `<th>${c.head}</th>`).join("")}</tr></thead><tbody>${
          rows.map(r => `<tr>${cols.map(c => `<td>${c.cell(r)}</td>`).join("")}</tr>`).join("")}</tbody></table></div>`
      : null;

    Api.get("/auth/me").then(r => { $("user-avatar").textContent = initials(r.user.fullName); }).catch(() => {});

    // ---- Overview ----
    Api.get("/admin/overview").then(o => {
      $("ad-total").textContent = o.totalConversations;
      $("ad-closed").textContent = `${o.closedConversationsPercent}%`;
      $("ad-escalated").textContent = `${o.escalationsPercent}%`;
      $("ad-rating").textContent = o.averageRating == null ? "–" : `${o.averageRating}/5`;
      $("ad-rating-note").textContent = o.feedbackCount ? `Based on ${o.feedbackCount} ratings` : "No feedback yet";
      const max = Math.max(1, ...o.week.map(d => d.count));
      $("ad-chart").innerHTML = o.week.map(d =>
        `<div><i style="height:${Math.max(2, Math.round(100 * d.count / max))}%" title="${d.count}"></i><small>${esc(d.label)}</small></div>`).join("");
      $("ad-status").innerHTML =
        `<div class="setting-row"><span>Open tickets</span><span class="status status-open">${o.openTickets}</span></div>
         <div class="setting-row"><span>Backend connection</span><span class="status status-done">Connected</span></div>`;
    }).catch(error => {
      ["ad-total", "ad-closed", "ad-escalated", "ad-rating"].forEach(id => { $(id).textContent = "–"; });
      showError("ad-status", error, "Could not load overview.");
    });
    function loadCustomers() {
  Api.get("/admin/customers").then(rows => {
    setHtml("ad-customers", list(rows, [
      { head: "NAME", cell: r => `<strong>${esc(r.fullName)}</strong>` },
      { head: "EMAIL", cell: r => esc(r.email) },
      { head: "REGISTERED", cell: r => esc(fmtDate(r.createdAt)) },
      { head: "STATUS", cell: r => esc(r.status) },
      {
        head: "",
        cell: r => `<button class="text-button" type="button"
          data-customer="${r.userId}"
          data-action="${r.status === "Blocked" ? "unblock" : "block"}">
          ${r.status === "Blocked" ? "Unblock" : "Block"}
        </button>`
      }
    ]) || '<p class="empty-state">No customers yet.</p>');
  }).catch(error =>
    showError("ad-customers", error, "Could not load customers.")
  );
}

$("ad-customers").addEventListener("click", async event => {
  const button = event.target.closest("[data-customer]");
  if (!button) return;

  try {
    await Api.post(
      `/admin/customers/${button.dataset.customer}/${button.dataset.action}`
    );
    showToast(button.dataset.action === "block"
      ? "Customer blocked."
      : "Customer unblocked.");
    loadCustomers();
  } catch (error) {
    showToast(error.message);
  }
});

    // ---- Knowledge base ----
    function loadArticles() {
      Api.get("/admin/articles").then(rows => {
        setHtml("ad-articles", list(rows, [
          { head: "TITLE", cell: r => `<strong>${esc(r.title)}</strong>` },
          { head: "CATEGORY", cell: r => esc(r.category) },
          { head: "STATUS", cell: r => `<span class="status ${statusClass(r.status)}">${esc(r.status)}</span>` },
          { head: "UPDATED", cell: r => esc(fmtDate(r.updatedAt)) },
          { head: "", cell: r => r.status === "Published"
              ? `<button class="text-button" type="button" data-article="${r.articleId}" data-to="Draft">Unpublish</button>`
              : `<button class="text-button" type="button" data-article="${r.articleId}" data-to="Published">Publish</button>` }
        ]) || '<p class="empty-state">No knowledge articles yet.</p>');
      }).catch(error => showError("ad-articles", error, "Could not load articles."));
    }

    function loadCategories() {
      Api.get("/admin/categories").then(rows => {
        $("art-category").innerHTML = rows.length
          ? rows.map(c => `<option value="${c.categoryId}">${esc(c.name)}</option>`).join("")
          : '<option value="">Add a category first</option>';
      }).catch(() => {});
    }

    $("new-article").addEventListener("click", () => { $("article-panel").hidden = !$("article-panel").hidden; });
    $("art-cancel").addEventListener("click", () => { $("article-panel").hidden = true; });

    $("article-form").addEventListener("submit", async event => {
      event.preventDefault();
      $("art-error").textContent = "";
      try {
        await Api.post("/admin/articles", {
          categoryId: Number($("art-category").value),
          title: $("art-title").value.trim(),
          content: $("art-content").value.trim(),
          status: $("art-status").value
        });
        event.currentTarget.reset();
        $("article-panel").hidden = true;
        showToast("Article saved.");
        loadArticles();
      } catch (error) { $("art-error").textContent = error.message; }
    });

    $("category-form").addEventListener("submit", async event => {
      event.preventDefault();
      const name = $("cat-name").value.trim();
      if (!name) return;
      try {
        await Api.post("/admin/categories", { name });
        $("cat-name").value = "";
        showToast("Category added.");
        loadCategories();
      } catch (error) { showToast(error.message); }
    });

    $("ad-articles").addEventListener("click", async event => {
      const button = event.target.closest("[data-article]");
      if (!button) return;
      try {
        await Api.post(`/admin/articles/${button.dataset.article}/status`, { status: button.dataset.to });
        loadArticles();
      } catch (error) { showToast(error.message); }
    });

    // ---- AI configuration ----
    function loadAi() {
      Api.get("/admin/ai-configuration").then(c => {
        setHtml("ad-ai", `<div class="setting-row"><span>Version</span><strong>${esc(c.versionNumber)}</strong></div>
          <div class="setting-row"><span>Status</span><span class="status status-done">${c.isActive ? "Active" : "Inactive"}</span></div>`);
        $("ai-model").value = c.modelName;
        $("ai-min").value = c.minConfidence;
      }).catch(error => showError("ad-ai", error, "Could not load the AI configuration."));
    }

    $("ai-form").addEventListener("submit", async event => {
      event.preventDefault();
      $("ai-error").textContent = "";
      try {
        await Api.post("/admin/ai-configuration", {
          modelName: $("ai-model").value.trim(),
          minConfidence: Number($("ai-min").value)
        });
        showToast("AI configuration saved.");
        loadAi();
      } catch (error) { $("ai-error").textContent = error.message; }
    });

    // ---- Policies ----
    function loadPolicies() {
      Api.get("/admin/policies").then(rows => {
        setHtml("ad-policies", list(rows, [
          { head: "POLICY", cell: r => `<strong>${esc(r.policyName)}</strong>` },
          { head: "VALUE", cell: r => esc(r.policyValue) },
          { head: "UPDATED", cell: r => esc(fmtDate(r.updatedAt)) },
          { head: "", cell: r => `<button class="text-button" type="button" data-policy="${esc(r.policyName)}">Edit</button>` }
        ]) || '<p class="empty-state">No system policies defined.</p>');
        window.__policies = rows;
      }).catch(error => showError("ad-policies", error, "Could not load policies."));
    }

    $("ad-policies").addEventListener("click", event => {
      const button = event.target.closest("[data-policy]");
      if (!button) return;
      const row = (window.__policies || []).find(p => p.policyName === button.dataset.policy);
      if (!row) return;
      $("pol-name").value = row.policyName;
      $("pol-value").value = row.policyValue;
      $("pol-value").focus();
    });

    $("policy-form").addEventListener("submit", async event => {
      event.preventDefault();
      $("pol-error").textContent = "";
      try {
        await Api.post("/admin/policies", { policyName: $("pol-name").value.trim(), policyValue: $("pol-value").value.trim() });
        event.currentTarget.reset();
        showToast("Policy saved.");
        loadPolicies();
      } catch (error) { $("pol-error").textContent = error.message; }
    });

    // ---- Refunds ----
    function loadRefunds() {
      Api.get("/admin/refunds").then(rows => {
        setHtml("ad-refunds", list(rows, [
          { head: "ORDER", cell: r => `<strong>#${esc(r.orderNumber)}</strong>` },
          { head: "AMOUNT", cell: r => esc(fmtMoney(r.amount)) },
          { head: "REASON", cell: r => esc(r.reason) },
          { head: "STATUS", cell: r => `<span class="status ${statusClass(r.status)}">${esc(r.status)}</span>` },
          { head: "DATE", cell: r => esc(fmtDate(r.initiatedAt)) },
          { head: "", cell: r => r.status === "Pending"
              ? `<button class="text-button" type="button" data-refund="${r.refundId}" data-to="Approved">Approve</button> <button class="text-button" type="button" data-refund="${r.refundId}" data-to="Rejected">Reject</button>`
              : (r.status === "Approved"
                ? `<button class="text-button" type="button" data-refund="${r.refundId}" data-to="Completed">Mark completed</button>` : "") }
        ]) || '<p class="empty-state">No refund requests.</p>');
      }).catch(error => showError("ad-refunds", error, "Could not load refunds."));
    }

    $("ad-refunds").addEventListener("click", async event => {
      const button = event.target.closest("[data-refund]");
      if (!button) return;
      try {
        await Api.post(`/admin/refunds/${button.dataset.refund}/status`, { status: button.dataset.to });
        loadRefunds();
      } catch (error) { showToast(error.message); }
    });

    // ---- Activity log ----
    Api.get("/admin/activity").then(rows => {
      setHtml("ad-activity", list(rows, [
        { head: "WHEN", cell: r => esc(fmtDateTime(r.createdAt)) },
        { head: "ACTION", cell: r => `<strong>${esc(r.actionType)}</strong>` },
        { head: "DETAILS", cell: r => esc(r.details || "") }
      ]) || '<p class="empty-state">No activity has been logged yet.</p>');
    }).catch(error => showError("ad-activity", error, "Could not load activity logs."));

    loadArticles();
    loadCategories();
    loadAi();
    loadPolicies();
    loadRefunds();
    loadCustomers();
  }

});


// =====================================
// 7. TOAST NOTIFICATIONS FUNCTION
// =====================================

function showToast(message) {

  const toast = document.getElementById("toast");

  if (!toast) return;

  toast.textContent = message;

  toast.classList.add("show");

  clearTimeout(window.toastTimeout);

  window.toastTimeout = setTimeout(() => {

    toast.classList.remove("show");

  }, 2600);

}

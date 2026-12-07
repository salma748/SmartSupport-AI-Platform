# Backend integration notes

The frontend is intentionally disconnected from the backend.

Before integration, agree on the following with the backend developer:
- Authentication mechanism and role names.
- Exact API routes and HTTP methods.
- DTO property names and validation rules.
- Conversation list/detail/message endpoints.
- Customer-safe order and refund endpoints.
- Ticket queue, assignment, status-history and internal-note endpoints.
- Knowledge article and category endpoints.
- Admin-only AI configuration, policy, analytics and audit-log endpoints.
- Error response format and pagination conventions.
- ASP.NET Core antiforgery requirements if cookie authentication is used.

ERD constraints to preserve:
- A customer may access only their own conversations and orders.
- Internal notes are not visible to customers.
- Conversation messages have an ordered sequence and sender type.
- Ticket and refund records are conversation-scoped in the supplied ERD.
- Refund eligibility is determined by backend policy; never decide eligibility in browser code.
- Admin-only operations must be authorized by the backend, not just hidden in the UI.

No endpoint names are assumed to be final in this prototype.

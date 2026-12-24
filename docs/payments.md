# Payments

The backend does not talk to payment systems. A separate payment gateway does: it knows the prices, opens the page where
the card is entered and reports what has been paid. The backend knows only packages of tokens.

```
website ── POST /api/billing/orders ──► backend ── POST /v1/checkouts ──► gateway
   │                                                                         │
   └──────────── page where the card is entered ◄──── address of the page ───┘
   │
   └─ back on the same page with ?order=… ── GET /api/billing/orders/{id} ──► backend ── GET /v1/checkouts/{id} ──► gateway
gateway ── signed POST /api/billing/notifications ──► backend
```

## Rules

- Only a signed-in person can order. The buyer comes from the session, the price from the gateway, the tokens from
  `Billing:Packages`. Nothing of that is read from the request.
- The address the buyer comes back to proves nothing. Tokens are credited when the gateway itself says that the order is
  paid, either in its answer or in a signed notification.
- An order is credited once, no matter how many answers and notifications arrive.
- A refund takes the tokens back, a partial one takes the same part of them. Spent tokens are not taken: the balance
  never becomes negative. A dispute counts as a full refund.

## What the backend expects from the gateway

All requests carry `Authorization: Bearer <PaymentGateway__ApiKey>`.

| Request | Answer |
|---|---|
| `GET /v1/plans` | `{ "items": [{ "code": "start", "price": 5, "currency": "USD" }] }`. The code is the identifier of a package. Packages without a plan are not sold |
| `POST /v1/checkouts` with `externalUserId`, `email`, `returnUrl`, `planCode`, `reference`, `locale`, `direct: true` and the header `Idempotency-Key` | `{ "id": "…", "url": "…" }`, where the address opens the page of the card at once. `400` with the code `email_refused` means that the payment will go through with another email |
| `GET /v1/checkouts/{id}` | `{ "status": "open" or "paid", "paymentStatus": "failed" or another }` |

Notifications have the form `{ "id", "type", "data": { "externalUserId", "reference", "planCode", "isFull", "totalRefunded" } }`.
The types are `payment.succeeded`, `payment.refunded` and `payment.disputed`; others are accepted and ignored. The header
`X-Gateway-Signature` is `v1=` and the hexadecimal HMAC-SHA256 of `<X-Gateway-Timestamp>.<body>` with
`PaymentGateway__SigningSecret`. A notification older than five minutes is refused. Any answer except 2xx means that it
has to be delivered again.

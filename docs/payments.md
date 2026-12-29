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
- A promo code is only passed on: the payment system knows what it is worth. `AcceptsPromo` of a package and `allowsPromo`
  of its plan both have to allow it.
- A refund of a single purchase takes the tokens back, a partial one takes the same part of them. Spent tokens are not taken: the balance
  never becomes negative. A dispute counts as a full refund.

## Subscriptions

A package with `Months` is a subscription: `Tokens` is what it gives every month, `Months` is how long one payment lasts.
A package without `Months` is bought once and its tokens do not expire.

- Every month starts with the full number of tokens, also in a subscription paid for a year. What is left is lost.
- Months are counted from the payment at the moment somebody looks, so there is no job that has to run.
- Tokens of the subscription are spent first, bought ones after them. A failed job returns them to where they came from.
- One subscription at a time. To change it the current one is canceled first; it works until the end of the paid time.
- A full refund or a dispute of the last payment ends the subscription at once.
- An account with a subscription is deleted only after the gateway has accepted the cancellation.

## Limits

`Limits` of a package say what comes with it: how many voices and projects a person can have, how many recordings are made
at the same time, and whether several texts can be voiced by one request. `Billing:FreeLimits` are for everybody else.

- With several paid packages the best of every limit counts.
- A subscription counts until the end of the paid time, a single purchase for ever, unless it was refunded completely.
- Limits stop only something new. Nothing is deleted when a plan is over. The REST API and MCP are the exception: they
  need a paid plan on every request.

## What the backend expects from the gateway

All requests carry `Authorization: Bearer <PaymentGateway__ApiKey>`.

| Request | Answer |
|---|---|
| `GET /v1/plans` | `{ "items": [{ "code": "start-month", "price": 5.99, "currency": "USD", "periodicity": "monthly", "allowsPromo": false }] }`. The code is the identifier of a package, the periodicity is `one_time`, `monthly` or `year`. Packages without a plan of the same length are not sold. The same package in another currency is one more plan with the currency in its code, such as `start-month-eur`; the order names it when the buyer chooses that currency |
| `POST /v1/checkouts` with `externalUserId`, `email`, `returnUrl`, `planCode`, `reference`, `locale`, `promoCode`, `direct: true` and the header `Idempotency-Key` | `{ "id": "…", "url": "…" }`, where the address opens the page of the card at once. `400` with the code `email_refused` means that the payment will go through with another email, `promo_refused` and `promo_not_allowed` that it will without the promo code. `409` with `already_subscribed` means that there is a subscription already |
| `GET /v1/checkouts/{id}` | `{ "status": "open" or "paid", "paymentStatus": "failed" or another }` |
| `POST /v1/subscriptions/{id}/cancel` | The subscription. The gateway repeats the cancellation by itself if the payment system does not answer |

Notifications have the form `{ "id", "type", "data": { "externalUserId", "reference", "planCode", "isFull", "totalRefunded",
"subscriptionId", "paymentId", "paidAt", "periodEnd" } }`; the last four only for subscriptions. The types are
`payment.succeeded` (also for every renewal), `payment.refunded`, `payment.disputed` and `subscription.canceled`; others
are accepted and ignored. The header
`X-Gateway-Signature` is `v1=` and the hexadecimal HMAC-SHA256 of `<X-Gateway-Timestamp>.<body>` with
`PaymentGateway__SigningSecret`. A notification older than five minutes is refused. Any answer except 2xx means that it
has to be delivered again.

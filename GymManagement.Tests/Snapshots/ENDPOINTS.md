# API Endpoints and Access

Generated from the running API by `EndpointSecurityTests`. Do not edit by hand.
The tests fail if an endpoint is anonymous or open to every role by mistake.

Total: 156 endpoints.

| Method | Route | Access | Roles | Rate limit |
|---|---|---|---|---|
| GET | `/` | Anonymous |  |  |
| GET | `/api/account` | Any logged-in user |  |  |
| PUT | `/api/account` | Any logged-in user |  |  |
| DELETE | `/api/account/photo` | Any logged-in user |  |  |
| PUT | `/api/account/photo` | Any logged-in user |  |  |
| GET | `/api/analytics/attendance-rate` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/analytics/members-growth` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/analytics/plans-distribution` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/analytics/revenue` | FinanceAccess | SuperAdmin |  |
| GET | `/api/analytics/summary` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/analytics/top-categories` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/audit-logs` | SuperAdminOnly | SuperAdmin |  |
| GET | `/api/audit-logs/actions` | SuperAdminOnly | SuperAdmin |  |
| GET | `/api/audit-logs/export` | SuperAdminOnly | SuperAdmin | expensive |
| POST | `/api/auth/accept-invite` | Anonymous |  | auth |
| POST | `/api/auth/change-password` | Any logged-in user |  |  |
| POST | `/api/auth/forgot-password` | Anonymous |  | auth |
| POST | `/api/auth/login` | Anonymous |  | auth |
| POST | `/api/auth/logout` | Anonymous |  |  |
| GET | `/api/auth/me` | Any logged-in user |  |  |
| POST | `/api/auth/refresh` | Anonymous |  | refresh |
| POST | `/api/auth/register` | Anonymous |  | auth |
| POST | `/api/auth/reset-password` | Anonymous |  | auth |
| POST | `/api/bookings` | BookingAccess | SuperAdmin, Admin, Member |  |
| POST | `/api/bookings/{id:int}/attend` | TrainerAccess | SuperAdmin, Admin, Trainer |  |
| POST | `/api/bookings/{id:int}/cancel` | BookingAccess | SuperAdmin, Admin, Member |  |
| GET | `/api/categories` | Anonymous |  |  |
| POST | `/api/categories` | AdminAccess | SuperAdmin, Admin |  |
| DELETE | `/api/categories/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/categories/{id:int}` | Anonymous |  |  |
| PUT | `/api/categories/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/check-ins` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/check-ins` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/expenses` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/expenses` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/expenses/summary` | FinanceAccess | SuperAdmin |  |
| DELETE | `/api/expenses/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/expenses/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/expenses/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/exports/check-ins` | AdminAccess | SuperAdmin, Admin | expensive |
| GET | `/api/exports/expenses` | FinanceAccess | SuperAdmin | expensive |
| GET | `/api/exports/members` | AdminAccess | SuperAdmin, Admin | expensive |
| GET | `/api/exports/memberships` | AdminAccess | SuperAdmin, Admin | expensive |
| GET | `/api/exports/payments` | FinanceAccess | SuperAdmin | expensive |
| GET | `/api/exports/report` | FinanceAccess | SuperAdmin | expensive |
| GET | `/api/me` | MemberAccess | Member |  |
| PUT | `/api/me` | MemberAccess | Member |  |
| GET | `/api/me/bookings` | MemberAccess | Member |  |
| POST | `/api/me/bookings` | MemberAccess | Member |  |
| POST | `/api/me/bookings/{id:int}/cancel` | MemberAccess | Member |  |
| GET | `/api/me/card` | MemberAccess | Member |  |
| PUT | `/api/me/health-record` | MemberAccess | Member |  |
| GET | `/api/me/memberships` | MemberAccess | Member |  |
| GET | `/api/me/payment-options` | MemberAccess | Member |  |
| GET | `/api/me/payment-requests` | MemberAccess | Member |  |
| POST | `/api/me/payment-requests` | MemberAccess | Member |  |
| POST | `/api/me/payment-requests/online` | MemberAccess | Member |  |
| GET | `/api/me/payment-requests/{id:int}` | MemberAccess | Member |  |
| POST | `/api/me/payment-requests/{id:int}/cancel` | MemberAccess | Member |  |
| GET | `/api/me/payment-requests/{id:int}/proof` | MemberAccess | Member |  |
| GET | `/api/me/payments` | MemberAccess | Member |  |
| GET | `/api/me/payments/{id:int}/receipt` | MemberAccess | Member |  |
| DELETE | `/api/me/photo` | MemberAccess | Member |  |
| PUT | `/api/me/photo` | MemberAccess | Member |  |
| GET | `/api/me/qr` | MemberAccess | Member |  |
| POST | `/api/me/qr/regenerate` | MemberAccess | Member |  |
| GET | `/api/me/visits` | MemberAccess | Member |  |
| GET | `/api/members` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/members` | AdminAccess | SuperAdmin, Admin |  |
| DELETE | `/api/members/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/members/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/members/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/members/{id:int}/account` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/members/{id:int}/account/temporary-password` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/members/{id:int}/bookings` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/members/{id:int}/card` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/members/{id:int}/health-record` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/members/{id:int}/payments` | AdminAccess | SuperAdmin, Admin |  |
| DELETE | `/api/members/{id:int}/photo` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/members/{id:int}/photo` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/members/{id:int}/visits` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/memberships` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/memberships` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/memberships/expiring-soon` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/memberships/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/memberships/{id:int}/cancel` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/memberships/{id:int}/freeze` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/memberships/{id:int}/payments` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/memberships/{id:int}/renew` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/memberships/{id:int}/unfreeze` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/notifications` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/notifications/read-all` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/notifications/unread-count` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/notifications/{id:int}/read` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/payment-requests` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/payment-requests/counts` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/payment-requests/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/payment-requests/{id:int}/approve` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/payment-requests/{id:int}/proof` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/payment-requests/{id:int}/reject` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/payments` | FinanceAccess | SuperAdmin |  |
| POST | `/api/payments/gateway/fake/complete` | MemberAccess | Member |  |
| POST | `/api/payments/gateway/webhook` | Anonymous |  | refresh |
| GET | `/api/payments/summary` | FinanceAccess | SuperAdmin |  |
| GET | `/api/payments/{id:int}/receipt` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/plans` | Anonymous |  |  |
| POST | `/api/plans` | AdminAccess | SuperAdmin, Admin |  |
| DELETE | `/api/plans/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/plans/{id:int}` | Anonymous |  |  |
| PUT | `/api/plans/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| PATCH | `/api/plans/{id:int}/status` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/public/gym` | Anonymous |  |  |
| GET | `/api/public/rules` | Anonymous |  |  |
| GET | `/api/public/stats` | Anonymous |  |  |
| GET | `/api/public/trainers` | Anonymous |  |  |
| GET | `/api/reports` | FinanceAccess | SuperAdmin | expensive |
| GET | `/api/sessions` | Anonymous |  |  |
| POST | `/api/sessions` | AdminAccess | SuperAdmin, Admin |  |
| DELETE | `/api/sessions/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/sessions/{id:int}` | Anonymous |  |  |
| PUT | `/api/sessions/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/sessions/{id:int}/available-members` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/sessions/{id:int}/bookings` | TrainerAccess | SuperAdmin, Admin, Trainer |  |
| POST | `/api/sessions/{id:int}/cancel` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/settings/gym` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/settings/gym` | AdminAccess | SuperAdmin, Admin |  |
| DELETE | `/api/settings/hero-image` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/settings/hero-image` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/settings/hours` | AdminAccess | SuperAdmin, Admin |  |
| DELETE | `/api/settings/logo` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/settings/logo` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/settings/payments` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/settings/payments` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/settings/rules` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/trainer/bookings/{id:int}/attend` | TrainerOnly | Trainer |  |
| GET | `/api/trainer/me` | TrainerOnly | Trainer |  |
| GET | `/api/trainer/sessions` | TrainerOnly | Trainer |  |
| GET | `/api/trainer/sessions/{id:int}/bookings` | TrainerOnly | Trainer |  |
| GET | `/api/trainers` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/trainers` | AdminAccess | SuperAdmin, Admin |  |
| DELETE | `/api/trainers/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/trainers/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/trainers/{id:int}` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/trainers/{id:int}/account` | AdminAccess | SuperAdmin, Admin |  |
| POST | `/api/trainers/{id:int}/account/temporary-password` | AdminAccess | SuperAdmin, Admin |  |
| DELETE | `/api/trainers/{id:int}/photo` | AdminAccess | SuperAdmin, Admin |  |
| PUT | `/api/trainers/{id:int}/photo` | AdminAccess | SuperAdmin, Admin |  |
| GET | `/api/users` | SuperAdminOnly | SuperAdmin |  |
| POST | `/api/users/admins` | SuperAdminOnly | SuperAdmin |  |
| GET | `/api/users/{id:int}` | SuperAdminOnly | SuperAdmin |  |
| POST | `/api/users/{id:int}/resend-invite` | SuperAdminOnly | SuperAdmin |  |
| PATCH | `/api/users/{id:int}/status` | SuperAdminOnly | SuperAdmin |  |
| POST | `/api/users/{id:int}/temporary-password` | SuperAdminOnly | SuperAdmin |  |
| ANY | `/health` | Anonymous |  |  |
| ANY | `/hubs/notifications` | AdminAccess | SuperAdmin, Admin |  |
| ANY | `/hubs/notifications/negotiate` | AdminAccess | SuperAdmin, Admin |  |

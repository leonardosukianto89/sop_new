# Administrator inbox for simulated email

The separate demo deployment can capture account invitations and password reset
messages locally. It never opens an SMTP connection in this mode. The administrator
can inspect the captured text under **Access & Users → Demo email inbox**. The inbox
and each preview check the currently active built-in administrator account in the
database. Ordinary demo users, API clients and anonymous visitors cannot open them.

## Deployment configuration

Set these values explicitly in the administrator-managed environment file:

```
Email__Provider=LocalDemo
DemoEmail__Enabled=true
DemoEmail__StorageRoot=/var/lib/sop-erp/demo-email
DemoEmail__RetentionDays=7
DemoEmail__MaxMessages=1000
DataProtection__KeysPath=/var/lib/sop-erp/data-protection
```

This is separate from `DemoData:Enabled`; turning on the adapter never runs the demo
seeder or changes business fixtures. The default provider remains SMTP. Disabling
the local adapter while selecting it causes delivery to fail with a clear code.
Both storage directories must be private, persistent, owned by the application user
and outside the application/web directory. Back up the environment, the Data
Protection key ring and captured-message directory together. A deployment/reset must
not discard those keys while retaining messages. Treat the key ring as a secret.

## Demonstrating invitations and recovery

1. As administrator, create a user using **Invite** and an `example.invalid`
   address. The result explicitly says the invitation was captured locally.
2. Open the inbox and preview that recipient's invitation. The preview records an
   audit entry without the body, recipient, URL or raw token. Use **Open activation
   or reset page**, set a password and sign in with the invited account.
3. An invitation expires after two days and is single use. **Resend Invite** sends
   a new capture and invalidates earlier invitation tokens. To retry after a storage
   failure, restore readiness and use Resend Invite; do not reuse the failed link.
4. Submit **Forgot Password** for the active account. Its response is the same as
   for unknown, disabled or administrator accounts. Only the administrator inbox
   exposes the simulated recovery message; anonymous pages never reveal its link.
5. Open that reset capture, change the password and sign in again. Reset links expire
   after one hour and are single use. Another request invalidates the previous link.

SMTP success and local capture have distinct audit actions (`*_EMAIL_SENT` and
`*_EMAIL_CAPTURED`). Delivery failure uses `*_EMAIL_FAILED` and a bounded error code.
The inbox displays its own readiness, receipt time and retention deadline in UTC.
It renders encoded plain text; it never embeds supplied HTML or remote images.
Action links are restricted to the application's activation/reset routes.

Captured bodies are encrypted using ASP.NET Data Protection. Retention expiry hides
the body; the administrator can explicitly remove expired captures. A full inbox,
unwritable storage or unavailable encryption keys makes readiness fail. Expired or
superseded account tokens remain invalid even while their email capture is retained.

This adapter demonstrates delivery into a local inbox; it does not prove external
email receipt, DNS, SMTP credentials or a production mail provider.

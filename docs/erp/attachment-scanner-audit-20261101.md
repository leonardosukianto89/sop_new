Attachment scanning and administrator retry

The demo uses the installed ClamAV daemon with official signature updates maintained by FreshClam. A loopback-only Python adapter sends bytes to `clamdscan --stream` through stdin; it does not write a plaintext temporary file. Exit code 0 means Clean, 1 means Infected, and errors/timeouts remain Failed. The adapter accepts at most 25 MB and four simultaneous scans. Its systemd service and ClamAV updater start independently of SSH.

Task attachments in Pending/Failed status show an explanation and an administrator retry button. Retry requires an active built-in administrator, permission to edit the linked resource and the current attachment version. It reuses the encrypted object and attachment/link, increments versions, and records ATTACHMENT_RESCAN with the result in the same database save. Infected/Clean/deleted objects cannot be forced through this retry path. Downloads remain blocked unless the real scanner returns Clean.

Validation must include scanner health, a harmless clean sample and the standard EICAR antivirus test sample in memory; browser retry of the existing quarantined QA attachment; successful clean upload/download and normal deletion; permission/stale-version protection; and retained object/link/audit metadata in PostgreSQL. The audit artifacts contain actual results rather than treating this document as proof of completion.

References: [ClamAV scanning](https://docs.clamav.net/manual/Usage/Scanning.html), [official signature updates](https://docs.clamav.net/manual/Usage/SignatureManagement.html).

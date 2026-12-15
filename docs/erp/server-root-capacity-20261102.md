# Demo server root capacity

The existing 50 GiB virtual disk had a 48 GiB `ubuntu-vg` volume group with 24 GiB
of unused extents. Its root ext4 filesystem was nearly full after retained release
archives and rollback copies accumulated. No additional virtual disk was purchased
or attached.

On 2 November 2026, 8 GiB of those existing extents was allocated to
`/dev/ubuntu-vg/ubuntu-lv`, and ext4 was grown online. The exact original LV size was
25,765,609,472 bytes (displayed as 24 GiB); the new size is 34,355,544,064 bytes
(displayed as 32 GiB). The initial exact-size guard rejected an assumed rounded size
before any mutation. The follow-up used the verified byte count and its single
8 GiB target, so retries cannot allocate additional space.

LVM metadata was backed up on the host at
`/var/backups/sop-erp-ubuntu-vg-before-20261102.vg`. Afterwards, the container saw
8.2 GiB available, the application remained active with zero service restarts and
its health check returned Healthy. Production database, archives and rollback
backups were preserved. No runtime-file deduplication or archive offload was applied.

Evidence: `artifacts/chrome-audit-20261029/server-volume-exact-space.json` and
`server-root-growth.json`. The guarded no-change attempt remains in
`server-root-growth-guarded-nochange.json`.

# Hostpanel Linode plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A virtual server plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs servers on Linode (Akamai
Cloud). It is owned and published by Innovayse. It is an external plugin: a separate .NET class library that references
only the published `Hostpanel.Sdk` package and implements `IVirtualServerPlugin` and `IVirtualServerListPlugin`.

- Plugin id: `linode`, type `Provisioning`, capabilities `virtualServer` and `virtualServerList`, server module
  `linode`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.6.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

One plugin instance serves every Linode account. The host sends the server record with each call and the plugin keeps no
state. The provisioning reference of a virtual server is its Linode id, a whole number as text. A plan is a Linode type
id (for example `g6-nanode-1`), an image is a Linode image id (for example `linode/ubuntu24.04`).

| Host operation | Linode API v4 call | Notes |
|---|---|---|
| Create | `GET /linode/instances` (filter on the label), `GET /regions/{region}/availability`, `GET /linode/types`, `GET /images`, `POST /linode/instances` | Keyed on the label and a tag. The plugin tags the instance `hostpanel-service-<service id>`. An instance that holds the label and carries the tag of the same service is the earlier attempt (`AlreadyApplied` with its reference); an instance that holds the label without that tag makes the name `NameInvalid`. The plan (in stock in the region of the settings) and the image are looked up first (`PackageUnknown`, `ImageUnknown`). The root password goes in `root_pass`, a key in `authorized_keys`, the paid backups are off. The call waits until the instance is running. An earlier attempt that is still being created is not answered but thrown, so the host asks again once its state is final. |
| Start, stop | `POST /linode/instances/{id}/boot`, `.../shutdown` | The state is read first; an instance already in the wanted state is `AlreadyApplied`. After the call the plugin waits until the platform shows the state. An instance that is changing state makes the call throw so the host retries. |
| Reboot | `POST /linode/instances/{id}/reboot` | Not waited for. An instance that is off is refused (`Other`). |
| Suspend, unsuspend | `PUT /linode/instances/{id}` tags, `shutdown` | Suspend writes the tag `hostpanel-suspended` first, then shuts the instance down. Start, reboot, plan change, rebuild and password reset are refused with `AccessDenied` while the tag is set. Unsuspend removes the tag and does not boot the instance. All other tags are kept. |
| Terminate | `DELETE /linode/instances/{id}` | Really deletes the instance and waits until the platform no longer holds it. Only the platform's own 404 answer, whose body is its `Not found` error, counts as already gone (`AlreadyApplied`). |
| Rebuild | `POST /linode/instances/{id}/rebuild` | Installs the image and sets the root password the host sent (`root_pass`), erases the disks, and boots. Answers no generated password. The wait takes the instance as up only after it has been seen to change, because the platform may go on showing the old state for a moment. |
| Change plan | `POST /linode/instances/{id}/resize` | The plan is looked up in the region of the instance. A plan with a smaller disk than the instance has is refused (`Other`). A running instance is marked first (see below). Waits until the platform shows the instance settled on the plan. |
| Reset root password | `GET /linode/instances/{id}/disks`, `POST .../shutdown`, `POST .../disks/{disk}/password`, `POST .../boot` | The platform sets the password of one disk and only while the instance is off. The instance needs exactly one disk with an ext3 or ext4 file system, otherwise the call is refused (`Other`). A running instance is marked, shut down, given the password and booted again. A password outside 6 to 128 characters is `PasswordRejected`. |
| Console | none | The API has no call for it (Lish works over SSH). A known instance answers `NotSupported`. |
| Usage | `GET /linode/instances/{id}` | Power state, the memory and disk of the plan and the monthly traffic the plan allows, in bytes. No processor or in use figures. |
| Plans, images | `GET /linode/types`, `GET /regions/{region}/availability`, `GET /images` | Every page is read. A plan the stock list of the region does not name as in stock is left out, and images that are private, deprecated or not yet available are left out. |
| List servers | `GET /linode/instances` | Pages of 100; the cursor is the number of the next page. |
| Test connection | `GET /linode/instances` | Never throws for a platform that cannot be reached. The count is `results`; Linode reports no version. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`.

### Fail closed

A refusal is decided from the HTTP status and the shape of the error body: an `errors` list in which every entry has a
`reason`. Only these answers are outcomes: `401` and `403` with such a body, and `404` whose body is exactly the one
error `Not found`, which is what tells an answer of Linode from one of a proxy in front of it. That `Not found` is the
only text of the platform that is compared; no other message is read, returned or logged. Everything else (429, 5xx, any
other 4xx such as a rejected request or a limit, a redirect, an answer that is not the platform's JSON, an answer larger
than 4 MiB or slower than 30 seconds, a platform that cannot be reached, a state change that has not happened after
ninety seconds, or three minutes for a create) is thrown as a `LinodeApiException`, so the host retries. The exception
has a kind (`RateLimited`, `ServerError`, `Unreachable`, `TimedOut`, `Unsettled` or `Unexpected`) and carries nothing of
the transport's own fault, whose text names the host and the port. The waits are measured on the clock, reads included.

The API token is only ever sent in the authorization header, over HTTPS, to `api.linode.com` on port 443: a server record
that names another host or a port, or that is saved without SSL, is treated as not configured, and an answer that finally
came from another address is thrown. JSON is read exactly: member names in their own case and numbers from numbers only.
The token and root passwords never appear in a log line, an exception message or a printed result.

## Credentials

The host server record supplies the **host name** `api.linode.com` (no other host is accepted), SSL on, the port empty
or 443 (no other port is accepted), and the **API token**: a Linode personal access token. One server record is one
account. The token needs read and write access to Linodes, Images and Account (for the stock of a region).

## Settings

| Key | Meaning |
|---|---|
| `region` | The id of the region new instances are created in, for example `us-east`. Lower case letters, digits and hyphens, starting with a letter, 2 to 32 characters. Required. The plan list shows the plans this region has in stock. |

## Behaviour to know

- **Passwords.** Linode applies the root password the host sends, so the plugin never answers a generated one. A repeated
  create answers `AlreadyApplied` and does not touch the instance, so it cannot say which password the first attempt set.
  If the answer of the first create is lost and the host sends another password with the retry, the instance keeps the
  first one, and the SDK has no value for that. A client in that state gets a known password by a reset or a rebuild.
- **Plan change and password reset power an instance off.** They write the tag `hostpanel-was-running` before the
  instance goes off. A retry that finds the tag brings the instance back to the running state and then removes the tag, and
  so does a refusal of the platform that left the instance as it was. An instance that was off stays off and is not marked.
  An interrupted plan change that left the instance busy makes the retry throw until the platform has settled.
- Tags are replaced as a whole by Linode, so a tag written by someone else between the read and the write can be lost.
  The window is one read and one write.
- Two first attempts of one create that run at the same moment can both find no instance and try to create one. Later
  retries find the instance that carries the tag of the service.
- A create retry that finds its earlier instance still being created throws until the platform has finished.
- A listing that runs while instances are created or deleted follows page numbers, so an entry can be seen twice or
  missed when the list shifts under it.
- Labels are accepted in lower case only (3 to 64 characters of letters, digits, hyphens, underscores and periods, none
  of the last three side by side or at an end), so a label read back is the label that was sent.

## Assumptions to verify against a real account

The tests run against a fake written from the Linode API documentation as it was understood when the plugin was written,
not against the real API. These points have not been checked and have to be before the first release:

- Error answers are `{"errors": [{"reason": "..."}]}`; an unknown resource is `404` with the single reason `Not found`;
  a bad or revoked token is `401` and a token without the scope is `403`, both with that shape.
- `GET /linode/instances`, `/linode/types`, `/images` and `/linode/instances/{id}/disks` answer
  `{"data": [], "page": 1, "pages": 1, "results": 0}` and take `page` and `page_size` (100 is allowed). The header
  `X-Filter: {"label": "..."}` narrows the instance list; the plugin does not rely on it being exact and keeps exact labels
  only.
- `GET /regions/{region}/availability` answers a plain JSON array of `{"region", "plan", "available"}`, lists every plan
  the region sells (a plan it does not list is not offered), and answers `404` with the `Not found` error for an unknown
  region.
- `POST /linode/instances` accepts `region`, `type`, `label`, `image`, `root_pass`, `authorized_keys`, `tags`,
  `backups_enabled` and `booted`, and answers `200` with the instance, which goes from `provisioning` through `booting` to
  `running`. A weak password is answered with an error that is thrown, not turned into a refusal.
- `POST .../boot`, `.../shutdown`, `.../reboot`, `.../resize` and `.../rebuild` take no or the documented body and answer
  `200`; a boot without a body is accepted. The instance shows `booting`, `shutting_down` or `rebuilding` on the way, and
  an instance that is off shows `offline` (the word `stopped` is read as off too).
- `POST .../resize` with `allow_auto_disk_resize` grows the disks, powers the instance off, moves it, and boots it again if
  it ran before; whether it boots it again is not assumed, the plugin boots it when it finds it off. The plan shown on
  the instance changes by the end of the move at the latest.
- `POST .../rebuild` sets `root_pass` and erases the disks, and after it the platform shows the instance as changing (not
  `running`) for at least one poll of three seconds before it is `running` again.
- `PUT /linode/instances/{id}` with `tags` replaces all tags and keeps other members. A tag of 3 to 50 characters of lower
  case letters, digits and hyphens is accepted.
- `POST .../disks/{disk}/password` takes `{"password": "..."}` and works on a powered off instance; the disk that holds
  the system is the only one with an ext3 or ext4 file system. The platform needs no waiting after it before a boot.
- An instance lists its IPv4 addresses (public and private) in `ipv4` and its IPv6 address with a prefix length in `ipv6`;
  its `specs` give `disk` and `memory` in megabytes and `transfer` in gigabytes.
- Public images have `is_public` true, `deprecated` false and `status` `available`; their ids are the ones accepted as
  `image`.
- The API has no console session call.
- Instance names: the plugin accepts lower case labels only.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

The marketplace pictures in `screenshots/` are rendered from the SVG sources in `design/`, which embed
`src/Innovayse.Hostpanel.Plugins.Linode/assets/icon.svg`.

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

## Brand assets

The Linode and Akamai names and logos belong to their owner and are used here only to identify the integration. The
logo is the file `https://assets.linode.com/akamai-logo.svg`, which the Linode website serves from its own asset host.
The brand and press pages of the owner refuse automated downloads, so this file is the logo as the owner's site itself
shows it.

- `src/Innovayse.Hostpanel.Plugins.Linode/assets/icon.svg` is that file, with its paths and colours unchanged. Only
  `role="img"` was added and a `<title>` set to `Akamai`.
- The cover and the screenshots show the logo in its own colours on a light ground, with clear space around it, at 1600
  by 1000.

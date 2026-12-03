# Hostpanel Linode plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A virtual server plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs servers on Linode (Akamai
Cloud). It is owned and published by Innovayse. It is an external plugin: a separate .NET class library that references
only the published `Hostpanel.Sdk` package and implements `IVirtualServerPlugin` and `IVirtualServerListPlugin`.

- Plugin id: `linode`, type `Provisioning`, capabilities `virtualServer`, `virtualServerList` and `virtualServerLocations`, server module
  `linode`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

One plugin instance serves every Linode account. The host sends the server record with each call and the plugin keeps no
state between calls except two marks per instance in the host's plugin store (see below). The provisioning reference of a virtual server is its Linode id, a whole number as text. A plan is a Linode type
id (for example `g6-nanode-1`), an image is a Linode image id (for example `linode/ubuntu24.04`).

| Host operation | Linode API v4 call | Notes |
|---|---|---|
| Create | `GET /linode/instances` (filter on the label), `GET /regions/{region}/availability`, `GET /linode/types`, `GET /images`, `POST /linode/instances` | Keyed on the label and a tag. The plugin tags the instance `hostpanel-service-<service id>`. An instance that holds the label and carries the tag of the same service is the earlier attempt (`AlreadyApplied` with its reference); an instance that holds the label without that tag makes the name `NameInvalid`. The plan (in stock in the location the host chose, or else the region of the settings) and the image are looked up first (`PackageUnknown`, `ImageUnknown`). The root password goes in `root_pass`, a key in `authorized_keys`, and the paid backups and the boot follow the product options (see Product options), off and booted by default. The call waits until the instance is running, or until it is off when the product option `booted` is `false`. An earlier attempt that is still being created is not answered but thrown, so the host asks again once its state is final. |
| Start, stop | `POST /linode/instances/{id}/boot`, `.../shutdown` | The state is read first; an instance already in the wanted state is `AlreadyApplied`. After the call the plugin waits until the platform shows the state. An instance that is changing state makes the call throw so the host retries. |
| Reboot | `POST /linode/instances/{id}/reboot` | Not waited for. An instance that is off is refused (`Other`). |
| Suspend, unsuspend | plugin store, `shutdown` | Suspend sets the suspended mark in the plugin store first, then shuts the instance down. Start, reboot, plan change, rebuild and password reset are refused with `AccessDenied` while the mark is set. Unsuspend clears the mark and does not boot the instance. No tag is written. |
| Terminate | `DELETE /linode/instances/{id}` | Really deletes the instance and waits until the platform no longer holds it. Only the platform's own 404 answer, whose body is its `Not found` error, counts as already gone (`AlreadyApplied`). |
| Rebuild | `POST /linode/instances/{id}/rebuild` | Installs the image and sets the root password the host sent (`root_pass`), authorizes the SSH public key the host sent (`authorized_keys`, left out when there is none; a key that is not one OpenSSH public key on one line is refused with `Other` before any call), erases the disks, and boots. Answers no generated password. The wait takes the instance as up only after it has been seen to change, because the platform may go on showing the old state for a moment. |
| Change plan | `POST /linode/instances/{id}/resize` | The plan is looked up in the region of the instance. A plan with a smaller disk than the instance has is refused (`Other`). A running instance is marked first (see below). The call is the documented cold migration: the platform powers the instance off, moves it and powers it on again. The plugin sends no boot of its own; it waits until the platform shows the instance on the plan and, for a marked instance, running. The platform may show the new plan while the instance still runs, so the move counts as over only after the instance has been seen in a state in between (the API has no word for a resize; it is a move to another host, which the status list calls `migrating`). A platform that leaves a marked instance off, or a move the wait never sees, is thrown as unsettled after the wait, and the retry finishes it. |
| Reset root password | `POST .../shutdown`, `POST /linode/instances/{id}/password`, `POST .../boot` | The platform documents the call as needing a powered off instance. The length of the password is checked first: one outside 7 to 128 characters (the plugin's own limit for a reset, see below) is `PasswordRejected` and nothing is changed. A running instance is then marked, shut down, given the password (`root_pass`) and booted again. The platform judges the strength of the password itself and documents no call that checks it without applying it, so a weak password is found only by the reset call, after the shutdown: the answer is HTTP 400 naming the field `root_pass`, which the plugin takes as `PasswordRejected`, a final answer the host does not retry, after it has booted the instance again and removed the mark. If another step is thrown after the shutdown, the plugin tries to boot the instance and remove the mark, and throws the original failure; a failed try leaves the mark, and the retry restores the instance. When the password is refused and the instance cannot be booted again, the failure of that boot is answered instead, because the refusal is final and no retry follows. |
| Console | none | The API has no call for it (Lish works over SSH). A known instance answers `NotSupported`. |
| Usage | `GET /linode/instances/{id}`, `.../stats`, `.../transfer` | Power state, the processor load (the latest sample of the statistics divided by the virtual processors of the plan, at most 100), the traffic used this month, the memory and disk of the plan and the monthly traffic the plan allows, in bytes. No memory or disk in use figures. |
| Locations | `GET /regions`, `GET /linode/types`, `GET /regions/{region}/availability` for each region | Every page of regions is read. Only regions that offer instances (`Linodes`) and report `ok` are listed, once each, with the plans the region has in stock (see Locations below). |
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
account. The token needs the scopes `linodes:read_write` and `images:read_only`; it needs no Account scope.

## Settings

| Key | Meaning |
|---|---|
| `region` | The id of the region new instances are created in when the host sends no location, for example `us-east`. Lower case letters, digits and hyphens, starting with a letter, 2 to 32 characters. Required. The plan list shows the plans this region has in stock. A location the host chose (from the location list) replaces it for that create; a location that is not a well formed region id is refused with `Other` before anything is sent, and the plan is looked up in the chosen region. |

## Product options

The operator enters these on the product that sells the server. A word is read by its exact spelling, an option that is
not set or has an empty value takes its default, and a known option with another word makes the create answer `Other` before anything is sent,
so a typo never buys the paid backups or leaves a server off. Options the plugin does not know are ignored.

| Option | Words | Default | Meaning |
|---|---|---|---|
| `backups` | `enabled`, `disabled` | `disabled` | `enabled` enrols the new server in the paid Linode Backup service (`backups_enabled`). The platform adds a charge for it. |
| `booted` | `true`, `false` | `true` | `false` leaves the new server powered off after it is created (`booted`). |

The plugin needs host version 0.12.0 or later, because it is built on Hostpanel.Sdk 3.19.0, which adds the location
catalogue and the location of a create to the contract (3.11.0 added the product options and the SSH key of a rebuild).

## Behaviour to know

- **Passwords.** Linode applies the root password the host sends, so the plugin never answers a generated one. A repeated
  create answers `AlreadyApplied` and does not touch the instance, so it cannot say which password the first attempt set.
  If the answer of the first create is lost and the host sends another password with the retry, the instance keeps the
  first one, and the SDK has no value for that. A client in that state gets a known password by a reset or a rebuild.
- **Plan change and password reset power an instance off.** They set the was running mark in the plugin store before the
  instance goes off. A retry that finds the mark brings the instance back to the running state and then clears the mark, and
  so does a refusal of the platform that left the instance as it was. An instance that was off stays off and is not marked.
  An interrupted plan change that left the instance busy makes the retry throw until the platform has settled.
- **Marks live in the plugin store, not in tags.** Linode replaces all tags of an instance in one write, so a mark kept
  in a tag could be lost when someone else wrote a tag. The plugin takes the host's plugin-wide store in its constructor
  and keeps the keys `instance:<id>:suspended` and `instance:<id>:was-running`, which are present or absent. The only tag
  the plugin writes is `hostpanel-service-<service id>`, once, at creation. A terminate clears the marks of the instance.
- **Account id label.** Linode needs no `serverAccountIdLabel`: one server record is one account and the plugin never asks
  the host for an account id.
- Two first attempts of one create that run at the same moment can both find no instance and try to create one. Later
  retries find the instance that carries the tag of the service.
- A create retry that finds its earlier instance still being created throws until the platform has finished.
- A listing that runs while instances are created or deleted follows page numbers, so an entry can be seen twice or
  missed when the list shifts under it.
- Labels are accepted in lower case only: 3 to 64 characters that start with a letter and hold letters, digits,
  hyphens, underscores and periods. Linode's own pattern also allows an end with a separator and a hyphen next to a
  period; the plugin asks for a letter or a digit at the end and for no two separators side by side, so a label read
  back is the label that was sent.
- **Status words.** `stopped` is the platform's maintenance mode and is read as powered off, like `offline`. An
  instance in `billing_suspension` is shown as suspended and is never settled, so an operation that needs a settled
  instance throws until the account has put it right.
- **Root passwords** are 7 to 128 characters for a create and a rebuild, as the API documents (`minLength` and
  `maxLength` of `root_pass`). The API documents no length limit for a reset: the same 7 to 128 is the plugin's own
  cautious choice there, so a password the platform would refuse for its length never costs a shutdown. Whether a
  password is strong enough is the platform's own calculation; the assumptions below say what the plugin does when the
  platform says no.

## Assumptions to verify against a real account

The tests run against a fake written from the Linode API documentation as it was understood when the plugin was written,
not against the real API. These points have not been checked and have to be before the first release:

- Error answers are `{"errors": [{"reason": "..."}]}`; an unknown resource is `404` with the single reason `Not found`;
  a bad or revoked token is `401` and a token without the scope is `403`, both with that shape.
- `GET /linode/instances`, `/linode/types` and `/images` answer
  `{"data": [], "page": 1, "pages": 1, "results": 0}` and take `page` and `page_size` (100 is allowed). The header
  `X-Filter: {"label": "..."}` narrows the instance list; the plugin does not rely on it being exact and keeps exact labels
  only.
- **Account limit on create:** the platform answers a create beyond the account limit with HTTP 400 and the reason
  `Account Limit reached. Please open a support ticket.` (no field; seen in
  <https://github.com/pulumi/templates/issues/184>). The plugin reads no reason text, so this is thrown as an
  `Unexpected` failure and the host retries; it is covered by `Create_AccountLimitReached_ThrowsUnexpectedAndCreatesNothing`.
- **Locations:** `GET /regions` answers the paged list of regions with `id`, `label` (for example `Newark, NJ`),
  `country` (lower case, for example `us`), `capabilities` and `status` (`ok` or `outage`). The plugin offers a region as
  a location only when its capabilities hold `Linodes` and its status is `ok`; the label is the name and the country is
  upper cased. The API gives no separate city, so none is reported. The plans of a location are the ones its
  `GET /regions/{region}/availability` list names as available, matched against `GET /linode/types` (read once).
- **Release gate:** `GET /regions/{region}/availability` answers a plain JSON array of
  `{"region", "plan", "available"}`, lists every plan the region sells (a plan it does not list is not offered), and
  answers `404` with the `Not found` error for an unknown region. The documentation does not say that the list holds
  every plan, so this has to be seen on a real account before the first release: a list that leaves plans out would
  hide plans that can be ordered.
- `POST /linode/instances` accepts `region`, `type`, `label`, `image`, `root_pass`, `authorized_keys`, `tags`,
  `backups_enabled` and `booted`, and answers `200` with the instance, which goes from `provisioning` through `booting` to
  `running`. A weak password is answered with an error that is thrown, not turned into a refusal.
- `POST .../boot`, `.../shutdown`, `.../reboot`, `.../resize` and `.../rebuild` take no or the documented body and answer
  `200`; a boot without a body is accepted. The instance shows `booting`, `shutting_down` or `rebuilding` on the way, and
  an instance that is off shows `offline` (the word `stopped` is read as off too).
- `POST .../resize` with `allow_auto_disk_resize` grows the disks, powers the instance off, moves it (a cold migration)
  and powers it on again if it ran before. The API documents a resize as a migration to a new host, and its status list
  has no word for a resize (there is no `resizing`), so the plugin expects the instance to show a state other than
  `running`, `offline` and `stopped`, `migrating` among them, for at least one poll of three seconds. The plan shown on
  the instance may change before that state shows, which is why the plan alone does not end the wait. When the platform
  never shows such a state within the wait, or does not power the instance on, the wait ends as unsettled and the retry
  finishes the job.
- `POST .../rebuild` sets `root_pass` and erases the disks, and after it the platform shows the instance as changing (not
  `running`) for at least one poll of three seconds before it is `running` again.
- The rebuild call accepts `authorized_keys` next to `root_pass` and installs the key for root, as
  `POST /linode/instances` does.
- `POST /linode/instances` with `backups_enabled` true switches the paid backups on in the same call, and with `booted`
  false creates the instance without booting it. The create waits for the state `offline` (the word `stopped` is read
  as off too) when `booted` is false, and an instance that is created off is expected to reach it after `provisioning`.
  That the platform does so has to be seen on a real account.
- `POST /linode/instances` accepts a tag of 3 to 50 characters of lower case letters, digits and hyphens.
- `GET /linode/instances/{id}/stats` answers `{"data": {"cpu": [[time in milliseconds, percent], ...]}}` with the
  percent of one virtual processor (it can pass 100 on a plan with several), and `GET /linode/instances/{id}/transfer`
  answers `{"used": bytes}`. The unit of `used` is bytes as the documentation reads; a plan whose statistics are not yet
  available (a new or powered off instance) may answer an error that is thrown, so the usage read is retried by the host.
- `POST /linode/instances/{id}/password` takes `{"root_pass": "..."}` and works on a powered off instance. The platform
  needs no waiting after it before a boot.
- A password that the strength check of the platform refuses is answered to that call with HTTP 400 and an error body in
  the platform's shape. The API documents the error (`Password does not meet strength requirement`) but not its HTTP
  status. Its page for 400 describes a problem with the request data, such as an invalid body. A 400 also answers a
  call to an instance that is busy or not powered off, so the plugin reads a 400 to this call as a refused password
  (`PasswordRejected`) only when an error of the body names the field `root_pass`, and never reads the error text. A 400
  that names no field, or another one, is thrown and the host retries. That the platform names the field for a weak
  password has to be seen on a real account.
- **Open question:** the documentation does not say whether the platform checks the strength of a password before it
  checks that the instance is powered off, and the API reference (version 4.215.0) lists no call that checks a password
  without applying it. If the strength were checked first, a reset sent to a running instance would reveal a weak
  password without a shutdown. That order is not documented, and a 400 for an instance that is not powered off would
  look the same as a 400 for a weak password, so the plugin sends nothing before the shutdown. A weak password costs one
  shutdown and one boot, and no retry, because `PasswordRejected` is final.
- An instance lists its IPv4 addresses (public and private) in `ipv4` and its IPv6 address with a prefix length in `ipv6`;
  its `specs` give `disk` and `memory` in megabytes and `transfer` in gigabytes.
- Public images have `is_public` true, `deprecated` false and `status` `available`; their ids are the ones accepted as
  `image`.
- The API has no console session call.
- Instance names: the plugin accepts lower case labels that start with a letter only.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

The marketplace pictures in `screenshots/` are rendered from the SVG sources in `design/`, which carry their own copy of the wide logo.

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

## Brand assets

The Linode and Akamai names and logos belong to their owner and are used here only to identify the integration. The
brand and press pages of the owner refuse automated downloads, so the files used are the ones the owner's site itself
shows.

- `src/Innovayse.Hostpanel.Plugins.Linode/assets/icon.png` is the square app icon that the Linode website serves,
  unchanged. The listing shows it small and on dark backgrounds, where a wide wordmark is not readable.
- The cover and the screenshots show the wide logo (the file `https://assets.linode.com/akamai-logo.svg`, which the
  Linode website serves from its own asset host) in its own colours on a light ground, with clear space around it, at 1600
  by 1000.

# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.4.0] - Unreleased

### Added

- A location catalogue (`IVirtualServerLocationPlugin`, capability `virtualServerLocations`): the regions from `GET /regions` that offer instances and report `ok`, each with the upper cased country code and the plans its `GET /regions/{region}/availability` list has in stock. A create uses the location the host chose and falls back to the `region` setting. This removes the README limitation that the region could only be a single setting.

### Changed

- Built on Hostpanel SDK 3.19.0, so the minimum Hostpanel version is 0.12.0.

- A test for the account limit answer of a create, and README notes on that answer and on the missing locations call in the SDK.

## [1.3.2] - 2026-11-25

### Fixed

- The minimum Hostpanel version is now 0.10.0, the first host that ships the plugin SDK this package is built on. The marketplace refused version 1.3.1 because the minimum was lower, so that version was never published.

## [1.3.1] - 2026-11-25

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at small sizes and on dark backgrounds.

## [1.3.0] - 2026-11-21

### Added

- A rebuild now authorizes the SSH public key the host sends. The key is checked like the one of a create, a key that
  is not one OpenSSH public key on one line is refused with `Other` before any call, and the `authorized_keys` member is
  left out of the request when there is no key.
- Product options on a create. `backups` (`enabled` or `disabled`, default `disabled`) switches the paid Linode Backup
  service on for the new server, and `booted` (`true` or `false`, default `true`) says whether the server is started
  after it is created. A create waits for the server to be off when `booted` is `false`. A known option with an empty
  value is not set. A known option with any other word is refused with `Other` before any request is sent.

### Changed

- The minimum host version is now 0.8.0, because the product options and the SSH key of a rebuild come with
  Hostpanel.Sdk 3.11.0. The create no longer has the paid backups and the boot fixed in the code.
- The snapshot and backup capabilities are not declared. The SDK contract accepts only `Succeeded`, `AlreadyApplied`
  or `Pending` from a repeated create and delete of a snapshot or a backup, and not `NotSupported`, so a plugin that
  cannot do both does not declare them. The firewall is not declared in this release either.

## [1.2.0] - 2026-11-21

### Changed

- The plugin is built on Hostpanel.Sdk 3.11.0. The virtual server console capability that release adds is not declared,
  because this plugin has no call that opens a console session and answers `NotSupported` to it.

### Fixed

- Usage no longer fails as a whole when the statistics or the traffic call of the platform fails. Those two calls are
  made only for a running instance that is not suspended, and a failed call leaves the processor load and the traffic
  figure out while the rest of the usage is still answered.

## [1.1.0] - 2026-11-20

### Added

- Usage now reports the processor load and the traffic used this month. They come from
  `GET /linode/instances/{id}/stats` (the latest processor sample, as a share of the virtual processors of the plan) and
  `GET /linode/instances/{id}/transfer`. The figures in use of memory and disk are still absent, because the platform
  reports none.

### Changed

- The suspended mark and the was running mark of an instance are kept in the host's plugin store, no longer in the tags
  of the instance, because Linode replaces all tags in one write and a tag written by someone else could be lost. The
  only tag the plugin writes is `hostpanel-service-<service id>`, once, when it creates the instance, and it is never
  rewritten. The plugin takes the plugin store in its constructor. An instance that an earlier version marked with a
  `hostpanel-suspended` or `hostpanel-was-running` tag is not recognised as marked any more; no host called the plugin
  before this release. A terminate clears the marks of the deleted instance.
- The plugin is built on `Hostpanel.Sdk` 3.10.0, pinned as `[3.10.0]`. `minHostVersion` is unchanged, because the plugin
  uses no member that is new since 3.7.0.

## [1.0.1] - 2026-11-12

### Changed

- A root password reset answers `PasswordRejected` only for an HTTP 400 that names the `root_pass` field. A 400 about
  something else, such as an instance that is busy or has to be offline, is thrown, so the host retries.
- When the platform refuses the password and the instance cannot be brought back to the running state, the failure of
  that restore is answered instead of the refusal, because the refusal is final and the host does not retry. A restore
  that throws is no longer tried a second time.
- A root password reset with a password the platform's strength check refuses (HTTP 400) is now answered as
  `PasswordRejected`, a final answer, after the instance has been booted again. Before, the 400 was thrown, the host
  retried, and every retry shut the instance down and booted it again. The documentation names no call that checks a
  password before the shutdown, so one shutdown and boot is still spent on the first try.
- A plan change now counts a move as over only after the instance has been seen changing state. A platform that shows
  the new plan while the instance still runs no longer ends the wait early.

### Fixed

- The README no longer says the root password limits of 7 to 128 characters are documented for a reset. The API
  documents them for a create and a rebuild only; for a reset they are the plugin's own cautious choice.
- Removed the settings in `.editorconfig` that referred to analyzers, folders and tools this repository does not have.
- The plugin is built on `Hostpanel.Sdk` 3.7.0, pinned as `[3.7.0]`.
- The secret mask of a printed root password and of the bodies that carry it is `SecretMask.Text` of the SDK, and the
  public `LinodeRootPassword.Mask` is gone.
- A call is sent, its body read and the address of the answer checked by `PluginHttp` of the SDK. The hand written
  bounded body reader, the deadline made with a linked token and `LinodeEndpoint.IsApiAddress` are removed. The sender
  maps every `PluginHttpFault` to the plugin's own `LinodeApiException` in one place, so the failure kinds and messages
  do not change. The headers and the body of an answer now each have the deadline of 30 seconds, where before one
  deadline covered both.
- A test proves with `PluginHttpContract.AssertRedirectIsNotFollowedAsync` that a client that does not follow redirects
  hands a redirect back as it is.

## [1.0.0] - 2026-11-12

### Added

- First release: the Linode virtual server plugin for Hostpanel, built on `Hostpanel.Sdk` 3.6.0. It creates, boots, shuts down, reboots, suspends, unsuspends and deletes instances, rebuilds them from an image, changes the plan, resets the root password, reads usage, lists plans, images and instances, and tests the connection. The console answers not supported, because the API has no call for it.
- The icon, cover and screenshots use the Akamai logo as the Linode website serves it, unchanged.

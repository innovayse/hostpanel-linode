# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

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

## [1.0.0] - 2026-11-12

### Added

- First release: the Linode virtual server plugin for Hostpanel, built on `Hostpanel.Sdk` 3.6.0. It creates, boots, shuts down, reboots, suspends, unsuspends and deletes instances, rebuilds them from an image, changes the plan, resets the root password, reads usage, lists plans, images and instances, and tests the connection. The console answers not supported, because the API has no call for it.
- The icon, cover and screenshots use the Akamai logo as the Linode website serves it, unchanged.

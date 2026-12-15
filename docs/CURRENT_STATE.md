# Current Engineering State

## Status

- ROS version and managed-update consent follow [bootstrap](../.sot/bootstrap.yaml) and [manifest](../.sot/manifest.yaml), respectively. Managed ROS pull requests and qualifying routine automatic updates remain subject to the declared consent and applicable gates.
- The Windows app supports configurable 1–4 column layouts per tab and width-aware clip previews. The native suite and isolated WPF fixture exercise the implementation.
- Multi-column layouts highlight individual cards rather than entire rows. Text cards place the first preview line beside the pin and delete controls when there is enough space; the second line can use the full card width.
- The app and verification projects target .NET 10.
- The initial public release distributes the self-contained, unsigned Windows x64 executable, redistribution notices, and SHA-256 checksums. The README links directly to the latest executable.

## Blockers

- Windows login auto-start behavior still needs observation separate from local registration and launch.
- An isolated launch of the downloadable executable and end-to-end clipboard capture on a supported Windows system are unverified.

## Next

Observe packaged launch, clipboard capture, and login auto-start under authorized Windows operator verification.

## References

- [Operating instructions](../AGENTS.md)
- [Source of Truth Index](SOT_INDEX.md)

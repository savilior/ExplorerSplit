- [x] Have you signed the [Contributor License Agreement](https://cla.opensource.microsoft.com/microsoft/winget-pkgs)?
- [x] Is there a linked Issue? No, this is a new package.

Manifests
- [x] Have you checked that there aren't other open [pull requests](https://github.com/microsoft/winget-pkgs/pulls) for the same manifest update/change?
- [x] This PR only modifies one (1) manifest
- [x] Have you [validated](https://github.com/microsoft/winget-pkgs/blob/master/doc/Authoring.md#validation) your manifest locally with `winget validate --manifest <path>`?
- [ ] Have you tested your manifest locally with `winget install --manifest <path>`?
- [x] Does your manifest conform to the [1.10 schema](https://github.com/microsoft/winget-pkgs/tree/master/doc/manifest/schema/1.10.0)?

New package: **Explorer2** 1.5.0, a free, open-source (MIT) Windows File Explorer replacement with tabs, a split view and dual-pane keys, built on the native shell views.

- Source and releases: https://github.com/savilior/ExplorerSplit
- Installer: the release's standalone zip (self-contained .NET 8, x64) as a portable app. `ArchiveBinariesDependOnPath` is set because the exe reads its `Tour` and `Bunny` folders next to it.
- The exe isn't code-signed yet.

I'm the author of the package.

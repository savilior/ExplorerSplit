# winget-pkgs PR for Explorer2 1.5.0 (NOT SUBMITTED: waiting for approval)

Manifests: `winget/manifests/s/savilior/Explorer2/1.5.0/` (version, installer, en-US locale; schema 1.10.0).

- Installer: the release's standalone zip, unpacked as a portable app. `ArchiveBinariesDependOnPath: true` puts the install folder on PATH instead of a symlink, because Explorer2.exe needs the `Tour` and `Bunny` folders next to it. Startup and *Replace Default File Explorer* then record the real exe path.
- SHA-256 `C46C4ADE…23CB8E6C` matches both our local zip and GitHub's digest for the uploaded asset.
- `winget validate` passed locally (winget v1.30.320). `winget search` finds no existing `savilior.Explorer2` or Explorer2 package.
- Not done: a local `winget install --manifest`. That needs the admin setting `LocalManifestFiles` turned on, which wasn't changed. The PR's own validation pipeline installs it in a VM.

## Things the reviewers may flag

- The exe isn't code-signed. That's allowed, but SmartScreen/Defender reputation checks in the pipeline sometimes add a `Validation-Defender-Error` or a manual-review label. If that happens, a moderator usually reviews it by hand. Reply on the PR; don't resubmit.
- The package installs with no Start menu shortcut (a portable zip). Users start it as `explorer2` from Run or a terminal, then can pin it. That's normal for portable packages.

## Steps to submit (run only after approval)

```powershell
gh repo fork microsoft/winget-pkgs --clone=false
git clone --filter=blob:none --no-checkout https://github.com/<your-github-user>/winget-pkgs "$env:TEMP\winget-pkgs"
git -C "$env:TEMP\winget-pkgs" sparse-checkout set --no-cone /manifests/s/savilior/
git -C "$env:TEMP\winget-pkgs" checkout -b savilior.Explorer2-1.5.0 origin/master
Copy-Item -Recurse winget\manifests\s\savilior "$env:TEMP\winget-pkgs\manifests\s\"
git -C "$env:TEMP\winget-pkgs" add manifests/s/savilior
git -C "$env:TEMP\winget-pkgs" commit -m "New package: savilior.Explorer2 version 1.5.0"
git -C "$env:TEMP\winget-pkgs" push -u origin savilior.Explorer2-1.5.0
gh pr create --repo microsoft/winget-pkgs --head <your-github-user>:savilior.Explorer2-1.5.0 --title "New package: savilior.Explorer2 version 1.5.0" --body-file winget\PR-body.md
```

The PR has to come from a fork. The first PR also asks you to agree to the Microsoft CLA, which you click yourself in the PR comment from the CLA bot.

## Later releases

After the first PR is merged, new versions can go through `wingetcreate update savilior.Explorer2 --version X.Y.Z --urls <standalone zip url> --submit`, or the same steps with a new version folder.

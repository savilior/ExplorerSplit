# Where to post (free), and in what order

Researched 2026-12-14. Rules change, so **read each place's own rules page on the day you post**. Reddit's pages couldn't be read from here (Reddit blocks automated reading), so every subreddit rule below is **unverified**. Check the sidebar and the rules tab, and message the mods if it's unclear.

## Order

1. **winget PR merged** (`winget/PR.md`) and **the demo GIF in the README**. Every post links to the repo, and `winget install savilior.Explorer2` makes the unsigned build easier to trust.
2. **AlternativeTo, right away.** The free review queue is "usually months long" by their own terms, so start that clock first.
3. **Show HN** (`show-hn.md`), Tuesday to Thursday, around 8–10 AM US Eastern. Post the first comment at once and stay a few hours to answer.
4. **Windows subreddits** (`reddit.md`) 2–4 days apart: r/Windows11, then r/windows, then r/software. Use a promo day or thread if the sub has one.
5. **Developer subreddits** with the technical angle (hosting `IExplorerBrowser` in WinForms, the no-injection dialog handoff): r/csharp's monthly side-projects thread, r/dotnet, r/coolgithubprojects.
6. **Product Hunt**, a week or two later, when you have screenshots, feedback and some stars.
7. **News tips** (Neowin, XDA, Windows Central, chipp.in) once there's traction. Mention the star count or the HN thread.
8. **awesome-windows PR** once the repo has 50+ stars (a hard requirement there).
9. **YouTuber emails** (`youtuber-email.md`) a few at a time, anytime after step 3.

## News and download sites

| Place | How | Rules that matter |
|---|---|---|
| AlternativeTo | Sign up → user icon → **Suggest new application**. Once it's listed, add it as an alternative to File Explorer, Total Commander and Files, and claim it as the developer | Free, but the review queue takes months; paid priority review exists. No vote manipulation, no multiple accounts ([terms](https://alternativeto.net/terms/)) |
| Neowin | Contact form (news tip), or the *Back Page News* forum, which credits tippers | Free. Site pages weren't readable from here |
| Windows Central | "Tip us" link in the menu, or email the editors | Free, no reply promised |
| XDA | Contact page → *Have a News Tip?* | Free ([contact](https://www.xda-developers.com/contact/)) |
| chipp.in (Martin Brinkmann, formerly of Ghacks) | Contact form | Ghacks was sold in Dec 2025 and Brinkmann left; his new site is likely the better target |
| FileHorse | Form at filehorse.com/submit | No fee on their page; they choose what to list |
| Softpedia, MajorGeeks | **Unverified.** Their submit pages couldn't be read; try their contact pages | n/a |
| Scoop Extras | PR a manifest to ScoopInstaller/Extras (fits a portable zip well) | Check their contributing guide; being unsigned may draw antivirus questions |

## Communities

| Place | How | Rules that matter |
|---|---|---|
| Hacker News, Show HN | news.ycombinator.com/submit, title starting `Show HN:` | It must be something people can run, made by you, and easy to try with no signup, and you must be around to discuss it. No voting rings and no asking for upvotes. "Quickly generated one-off projects" are excluded. Title limit is 80 characters ([rules](https://news.ycombinator.com/showhn.html)) |
| Product Hunt | Personal account; schedule a launch up to 30 days ahead (goes live 12:01 AM PT) | Free. **Never ask for upvotes**; that can disqualify the launch |
| r/Windows11, r/windows, r/Windows10, r/software, r/dotnet, r/freeware | Post with the right flair | **Unverified.** Look for promo days, the 10% (9:1) self-promotion rule and karma or account-age limits |
| r/csharp | The monthly side-projects thread | Unverified; posts there should benefit readers, not just advertise |
| r/coolgithubprojects | Post | Unverified (old sidebar): must be on GitHub; your own projects are welcome; reposts only after 6+ months with new features |
| r/SideProject | Post | Unverified; generally fine with promotion |
| r/productivity | Probably not | Unverified; one source says no self-promotion (their Discord has a #self-promotion channel) |
| r/opensource | **Skip** | News reports (Oct 2026, not the sub's own page) say it now requires projects 1+ year old with several contributors, and rejects AI-built projects |
| r/WindowsHelp | Skip | Support only |

## Lists

| Place | How | Rules that matter |
|---|---|---|
| [0PandaDEV/awesome-windows](https://github.com/0PandaDEV/awesome-windows) | "Add Application" issue template, or a PR with one item, alphabetical | **Needs 50+ stars** and recent activity. Its guide says it rejects "vibecoded" apps |
| Awesome-Windows/Awesome | Gone (404) | n/a |

## Expect these questions

- **"Is it AI-built?"** The commits are co-authored with Claude, and r/opensource, awesome-windows and Show HN's guidelines all care. Answer honestly and up front: you designed it, use it daily and maintain it, and an AI assistant helped write the code.
- **"Why is it unsigned?"** Say so in every post and point to the SHA-256 checksums on the release page.

# Corruption

**A lewd levelling plugin for FINAL FANTASY XIV. 18+ only.**

Play your favourite animation mods with someone nearby, build arousal together, climax, and level up through the tiers of corruption. Bond with your favourite partners, unlock titles, shop with Sins, and get marked up through [Cummy](https://github.com/RaylaPetal/cummy).

No server, no accounts, no pairing codes. Everything stays on your own PC.

---

## Installing

1. In game, type `/xlsettings` and open **Experimental**.
2. Under **Custom Plugin Repositories**, add this URL and save:
   ```
   https://raw.githubusercontent.com/RaylaPetal/corruption/main/repo.json
   ```
3. Open `/xlplugins` and install **Corruption**.

**You'll also need:** Penumbra, SimpleHeels, and a sync service such as Lightless. Your partner needs Corruption too, and you need to be synced with each other.

**Nice to have:** [Cummy](https://github.com/RaylaPetal/cummy) (add `https://raw.githubusercontent.com/RaylaPetal/cummy/main/repo.json`), Glamourer, Moodles and Intiface Central.

## Getting started

1. Log in. A welcome window walks you through setup: difficulty, personality, anatomy and what you'd like to show.
2. Open `/corr`, go to **Acts**, and tick the Penumbra mods whose animations should count.
3. Find a partner with Corruption, stand within 3 yalms of each other, and play your animations.
4. Watch the HUD fill up. It tells you if something's missing.

Your animations don't need to match. Each of you just plays something from your own picked mods.

---

## What's inside

### 🔥 Scenes and climaxes
- Arousal builds while you play together. Hit 100 and you climax, or climax by hand from 70.
- **Choose where it lands:** after you climax, a quick picker lets you pick a spot on your partner.
- **Finish together:** tell your partner you're close, or start a countdown so you both go at once.
- **Rhythm counts:** a faster pace builds arousal quicker.
- A summary pops up when a scene ends, with XP, Sins, climaxes and who it was with.

### 📈 Levels and prestige
- Climb from level 1 to 100 through the corruption tiers.
- At 100, **prestige** for a star and a permanent XP boost.
- Watchers, streaks, bonds and the Cummy layers you're wearing all add XP.

### 💞 Bonds
- Bond with up to **3** favourite partners from **Nearby**.
- Each bond grows with time together and unlocks perks with that partner: faster arousal, climax rewards and more XP.

### 🎭 Personality and titles
- Pick a personality (Shy, Dominant, Hypersexual…) and traits, each with a perk and a catch. Some pairs have chemistry.
- Earn **titles** from levels, achievements and the shop. Wear one over your nameplate for a small bonus.

### 🛍️ Shop, goals and achievements
- Earn **Sins** from check-ins, scenes and goals, and spend them on boosts, charms, titles and more.
- Daily and weekly **goals**, plus achievements to hunt, some hidden.

### 💦 Cummy extras
- Get layered where your partner climaxes, creampied when they finish inside, and lick each other clean.
- Wearing layers earns bonus XP.

### 🤰 Pregnancy (optional)
- Off until you turn it on. Carriers get a cycle, and a creampie at the right time might take.
- It stays secret until a Pregnancy Test or until you start showing, then comes cravings and a birth.

### 🌙 And more
- **Solo play:** mark mods to count alone, at a reduced rate for a limited time each day.
- **Moon events:** Full Moon and New Moon follow Eorzea's moon and boost arousal or Sins.
- **Toys:** connect through [Intiface Central](https://intiface.com/central/) and they follow your arousal or your movement.
- **Moodles** and **tier looks** through Glamourer or Penumbra.
- **Nameplate text** that shows your tier and arousal to synced players.

---

## Commands

| Command | What it does |
| --- | --- |
| `/corr` | Open the main window |
| `/corr climax` | Climax by hand (70+ arousal) |
| `/corr close` | Tell your partner you're close |
| `/corr together` | Ask your partner to finish together |
| `/corr hud` | Show or hide the HUD |
| `/corr plate` | Show or hide your nameplate text |
| `/corr hide` | Hide from other players (scenes stop) |
| `/corr clear` | Hide Corruption from your screen, for screenshots |
| `/corr pause` / `/corr resume` | Safeword on and off |
| `/corr changelog` | See what's new |

## Safety and privacy

- **Safeword:** Ctrl+Shift+End (or `/corr pause`) stops everything at once, toys included.
- **Hide me:** `/corr hide` makes you invisible to other Corruption players.
- **Only synced players** ever see your Corruption info. Everyone else sees nothing.
- **Your progress is yours.** It's saved on your PC, with daily backups kept automatically. Export or import it any time from **Settings → Backup**.
- **Lalafells** can't take part, as themselves or as a partner. Their progress is kept in case they change race.

---

## Help and support

Found a bug or need a hand? [Open an issue](https://github.com/RaylaPetal/corruption/issues) or message `raylapetal` on Discord. The **?** button in the main window has both.

Enjoying Corruption? You can support it on [Ko-fi](https://ko-fi.com/raylapetal) or [Patreon](https://www.patreon.com/cw/RaylaPetal). 💜

---

## For developers

<details>
<summary>Plugin API, building and releasing</summary>

**Plugin API:** other plugins can read Corruption's state, hear events, and (with the player's consent under **Settings → Other plugins**) breed, add arousal or ask for a climax. Copy [`Corruption.Api/CorruptionIpc.cs`](Corruption.Api/CorruptionIpc.cs) into your plugin: it documents every gate, record and outcome. Call everything from the framework thread.

**Building:**
```
git clone --recursive <this repo>
dotnet build Corruption.slnx
dotnet test --project Corruption.Tests/Corruption.Tests.csproj
```
Needs the .NET 10 SDK and Dalamud installed once. A Debug build loaded as a dev plugin has a **Debug** tab with a simulated partner.

**Releasing:** bump `<Version>` in `Corruption/Corruption.csproj`, commit to `main`, and push a matching tag (`v0.1.1.0`). The workflow builds, tests, publishes and updates `repo.json`. A tag ending in `-testing` publishes a testing build only.

</details>

## Credits and licence

Licensed under the **GNU AGPL v3** (see `LICENSE.md`).

- Mod scanning and pose reading adapted from PoseKit (AGPL-3.0); the SimpleHeels tag approach from CoPose.
- Nameplate overlay and the Glamourer, Moodles and Intiface wrappers adapted from Oathbound, using [KamiToolKit](https://github.com/MidoriKami/KamiToolKit).
- Toy response follows [Entwine](https://github.com/Kyuwu/Entwine) (MIT).
- Toys via [Buttplug](https://github.com/buttplugio/buttplug); Glamourer via [Glamourer.Api](https://github.com/Ottermandias/Glamourer.Api); Penumbra via [Penumbra.Api](https://github.com/Ottermandias/Penumbra.Api).

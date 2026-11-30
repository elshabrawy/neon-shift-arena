# Store optimisation & marketing plan

## Target markets (priority order)
Egypt · Saudi Arabia · UAE · Kuwait · Qatar · Morocco · Algeria · Jordan. Arabic-first puzzle games are rare, so it's easier to rank there.
Set the Arabic listing as the **primary** listing in those countries (Play Console → Custom store listings by country).

## Arabic keywords (iOS keyword field, 100 chars, comma separated, no spaces)
```
لغز,ألغاز,ألوان,تحدي,ذكاء,مكعبات,نيون,ثلاثي الأبعاد,لعبة عربية,أونلاين,مع صديق,رمضان
```
Google Play has no keyword field: put the same words naturally into the short and full description.

**Arabic title idea (30 chars):** نيون شيفت: ألغاز الألوان
**Arabic subtitle (iOS, 30 chars):** تحدَّ أصدقاءك بمزج الألوان

## Screenshots (order matters: most people only see the first two)
1. Gameplay mid-PRISM BURST, caption: **"Mix colours. Paint your rival."** / **«امزج الألوان. لوّن لوحة منافسك»**
2. 1v1 battle with the paint comet flying, caption: **"Real-time 1v1 duels"** / **«تحدٍّ مباشر 1 ضد 1»**
3. Campaign wheel, caption: **"60 levels"** / **«60 مرحلة»**
4. Daily puzzle + leaderboard (My Country), caption: **"Beat your country every day"** / **«نافس بلدك كل يوم»**
5. Ramadan Nights theme
Make Arabic screenshots with the game set to Arabic (RTL UI).

## Store video (15–30 s)
0–3 s: the "rotate → paint the rival" moment (the hook) · 3–10 s: chain of bursts + OVERDRIVE · 10–15 s: WIN screen + logo.
No menus in the first 5 seconds.

## Short-form video (TikTok / Reels / Shorts)
The game saves a best-moment replay + screenshot after each match, and players can now share results with one tap.
Post 3 clips a week: "can you solve today's puzzle in fewer drops?", satisfying Prism chains, close Sudden Death finishes.

## Ramadan event (in game)
`Progress.EventActive` turns on **double XP** and a menu banner during Ramadan (dates in `Progress.cs`).
Two weeks before Ramadan: update the store screenshots to the Ramadan Nights theme and post the event in the description's first line.

## Still to do (outside the code)
- Move the server to a VPS (`host/vps/README.md`) and update `Settings.DefaultServer`.
- Replace the generated announcer voices with studio recordings (`client/Assets/Resources/Voice/{en,ar}`).
- Add analytics (e.g. Firebase Analytics or GameAnalytics): needs your own project/key. Track tutorial completion, day-1 / day-7 retention, matches per session.
- Update `Share.StoreLink` in `Native.cs` once the App Store link exists (it currently points to Google Play).

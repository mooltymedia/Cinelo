# How Cinelo works

[Back to the main page](../README.md) · [Version française](fonctionnement.md)

## Duels

Click the poster of the movie you prefer. With the keyboard, the ← → arrows highlight a movie, Enter confirms and Esc cancels. With "Quick choice" in the Settings, the arrows choose right away. "Skip" (↓) moves on without touching the ranking, and "Undo" (Ctrl+Z) takes back the last choice and shows that duel again.

"Set aside" removes a movie you haven't seen or don't care about: it leaves the duels and the ranking, but its past duels are kept. The other movie stays and gets a new opponent. You can bring a movie back from the ranking.

After each choice, the "Last duel" strip shows the new rank, Elo and record of both movies. During a duel, nothing is shown by default, so that your choice stays yours. The option "Show each movie's rank and stats during duels" adds:

- the rank, Elo and record of each movie;
- a golden "Favorite" badge on the movie most likely to win according to its Elo, with the percentage;
- an ice blue border and an "Unbeaten" tab on a movie that has never lost.

A duel is a big one when both movies are in the top 10, 20, 50 or 100. The screen then goes dark, spotlights sweep the room and a golden title appears. The higher the level, the richer the scene. To keep these duels rare, a level only counts once enough movies are ranked:

| Level | Ranked movies needed |
|---|---|
| Top 10 | 40 |
| Top 20 | 80 |
| Top 50 | 200 |
| Top 100 | 400 |

Animations and sounds can be turned off separately in the Settings. The speaker button or the M key also turns the sounds off. Cinelo contains no audio files: it computes its sounds when it starts.

## Profiles

Each profile has its own duels, ranking and movies set aside. The profile button, at the top right, switches profiles, and "Manage profiles..." adds, renames or deletes them, and can reset a ranking: duels, scores and ranks are erased after a warning, movies set aside stay set aside, and "Undo the reset" brings the duels back for 30 days, along with those played since. Renaming a profile keeps its ranking: for someone else, use "Add a profile".

A profile moves between devices with "Link a device", in the profiles window: duels, movies set aside and the list of movies in the folder stay up to date on both sides, without replacing what was played on either. No poster or video file name is sent.

## Movies offered

Each profile chooses where its movies come from: "My folder", "Famous movies" or "Both". A new installation starts with "Famous movies". Changing this choice never deletes duels: hidden movies come back with their ranking if you switch back.

The famous movies list comes with Cinelo: 292 movies, including 100 from France. A movie in your folder is recognized by its TMDB number, or by its French or English title and its year.

Movies that are too adult (sex, gore, extreme violence) are not offered. Ten famous movies were removed for this reason: Saw, Friday the 13th, A Clockwork Orange, The Exorcist, Kill Bill: Volume 1, The Fly, The Thing, A Nightmare on Elm Street, Going Places and Scarface. They no longer appear in duels or in the ranking, even if you had already ranked them; their duels stay in the database. If they are in your folder, they are still offered. A movie that TMDB marks as adult is never offered, even from your folder.

## Posters

The famous movies have their poster in the app, with no key and no internet. It comes from [TMDB](https://www.themoviedb.org/), in English or in French depending on the language. With a TMDB key in the Settings of the PC, Cinelo also downloads the poster of the movies in your folder whose file name contains `tmdbid`. A phone linked to that PC gets the same ones, with no key. A movie without a poster shows its title.

## Language

Cinelo is available in English and in French. The first time, it follows the language of Windows, and English is used for any other language. The "Language" choice in the Settings applies to all profiles, the next time Cinelo starts.

In English, the famous movies have their English title, on screen and on their poster. French movies keep their French title unless they are well known under an English one. With a TMDB key, the details and posters of the movies in your folder are downloaded again after a language change. Duels and rankings don't change.

## Elo ranking

Every movie starts with 1500 points. After a duel, each movie wins or loses `K × (result − expected result)`, where the expected result is `1 / (1 + 10^((opponent's Elo − Elo) / 400))`. The K factor depends on how many duels the movie has played:

| Duels played | K |
|---|---|
| fewer than 10 | 40 |
| 10 to 29 | 20 |
| 30 or more | 10 |

## How pairs are chosen

- The movies seen in the last duels (up to 10) are left out.
- As long as some movies have no duel yet, the first movie is picked among them, so each duel brings at least one new movie into the ranking.
- Then the first movie is picked at random, with better odds for movies with few duels and lower odds for movies often skipped.
- Its opponent is one it hasn't faced yet, preferably with a close Elo.
- Any movie can appear on the left or on the right.

## Ranking

The "Ranking" button (Ctrl+L) lists the movies by Elo, with their duels and win rate. Movies with the same Elo share the same rank. The top three get a gold, silver or bronze medal, as long as they have won at least one duel. Three tabs separate the ranked movies, those without duels and those set aside. The search looks at the title, in French and in English, the original title and the director.

At the top left of the duel screen, a bar shows how far you've come: ranked movies (at least 1 duel), stable (10 duels) and reliable (30 duels).

## Automatic copy

Windows erases the data of the Microsoft Store version when you uninstall it. So this version keeps a copy of your profiles, duels and ranking in the `Cinelo` folder of your Documents, updated every 5 minutes and when you close it. After reinstalling, Cinelo offers to bring it back the first time it starts. The link with your other devices, the movie folder and the TMDB key are not included, so you'll need to set them up again. If OneDrive backs up your Documents, the copy goes there too.

The other versions don't need it: uninstalling them leaves your data in place.

## One window

Cinelo opens only once on your PC, even if you have both the Microsoft Store version and another one: starting it again brings back the window already open. Another user of the PC can open their own.

## Updates

When it starts, Cinelo asks GitHub for the latest version. If there is a newer one, a message appears at the bottom of the window. "Update" downloads it while you keep playing, then "Restart" installs it and opens Cinelo again. "What's new" opens the page of that version and "Later" hides the message until the next start. Your duels, settings and posters are not touched.

Nothing about your movies or profiles is sent. You can turn this off in the Settings, with "Tell me when a new version is available". Without internet, nothing is shown.

# How MooltyMovie works

[Back to the main page](../README.md) · [Version française](fonctionnement.md)

## Duels

Click the poster of the movie you prefer. With the keyboard, the ← → arrows highlight a movie, Enter confirms and Esc cancels. With "Quick choice" in the Settings, the arrows choose right away. "Skip" (↓) moves on without touching the ranking, and "Undo" (Ctrl+Z) takes back the last choice and shows that duel again.

"Set aside" removes a movie you haven't seen or don't care about: it leaves the duels and the ranking, but its past duels are kept. The other movie stays and gets a new opponent. You can bring a movie back from the ranking.

After each choice, the "Last duel" strip shows the new rank, Elo and record of both movies. During a duel, you always see:

- the rank, Elo and record of each movie;
- a golden "Favorite" badge on the movie most likely to win according to its Elo, with the percentage.

A duel is a big one when both movies are in the top 10, 20, 50 or 100. The screen then goes dark, spotlights sweep the room and a golden title appears. The higher the level, the richer the scene. To keep these duels rare, a level only counts once enough movies are ranked:

| Level | Ranked movies needed |
|---|---|
| Top 10 | 40 |
| Top 20 | 80 |
| Top 50 | 200 |
| Top 100 | 400 |

Animations and sounds can be turned off separately in the Settings. The speaker button or the M key also turns the sounds off. MooltyMovie contains no audio files: it computes its sounds when it starts.

## Profiles

Each profile has its own duels, ranking and movies set aside. The profile button, at the top right, switches profiles, and "Manage profiles..." adds, renames or deletes them, and can reset a ranking: duels, scores and ranks are erased after a warning, movies set aside stay set aside, and "Undo the reset" brings the duels back for 30 days, along with those played since. Renaming a profile keeps its ranking: for someone else, use "Add a profile".

A profile moves between devices with "Link a device", in the profiles window: duels and movies set aside stay up to date on both sides, without replacing what was played on either. No poster is sent.

## Movies offered

The list comes with MooltyMovie: 507 movies. Each profile chooses its movies, whatever the app's language:

| Choice | Movies offered | Number |
|---|---|---|
| Worldwide | Movies known everywhere | 289 |
| French | The same ones and French movies | 389 |
| English | The same ones and more British and American movies | 407 |

A new profile follows the language: "French" in French, "English" in English, otherwise "Worldwide". Changing the choice erases nothing: a movie you have already ranked stays in the ranking, but no longer comes up in duels if it is not offered anymore.

Movies that are too adult (sex, gore, extreme violence) are not offered. Ten movies were removed for this reason: Saw, Friday the 13th, A Clockwork Orange, The Exorcist, Kill Bill: Volume 1, The Fly, The Thing, A Nightmare on Elm Street, Going Places and Scarface. They no longer appear in duels or in the ranking, even if you had already ranked them; their duels stay in the database.

## Posters

The posters are in the app, so it doesn't need the internet to show them. They come from [TMDB](https://www.themoviedb.org/), in French for "French" profiles when the French title is different, and in English otherwise.

## Language

MooltyMovie is available in English, French, Spanish, Brazilian Portuguese, German and Italian. The first time, it follows the language of Windows, and English is used for any other language. The "Language" choice in the Settings applies to all profiles, the next time MooltyMovie starts.

Movie titles follow the app's language. Changing the language doesn't touch duels, rankings or the choice of movies.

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

## Players' ranking

A movie can have a rank among all players. It shows in a blue "Players 12th" label, with a blue border around the poster during duels, and next to the title in the ranking. The "Players" tab of the ranking lists every movie that has a rank, with the number of players and your own rank. A movie's score is the same for everyone, but its rank is counted among the movies your profile has chosen ("Worldwide", "French" or "English"). A movie judged by fewer than 20 players has no rank, so nothing is shown.

MooltyMovie asks for your agreement the first time it starts. If you take part, at most once a day and for each profile with at least 30 duels, it sends the score and number of duels of its movies, without any name or e-mail. Profile names are never sent. Linked devices count as one player. Unticking "Take part in the players' ranking" in the Settings deletes these scores from the server, as soon as the device is online. Do it before uninstalling MooltyMovie: otherwise the scores stay for up to two years after the last time they were sent. If you don't take part, you still see the ranking. Without internet, the last one received stays.

## Ranking

The "Ranking" button (Ctrl+L) lists the movies by Elo, with their duels and win rate. Movies with the same Elo share the same rank. The top three get a gold, silver or bronze medal, as long as they have won at least one duel. Tabs separate the ranked movies, those without duels and those set aside; the "Players" tab is described below. The search looks at the title, in French and in English, the original title and the director.

At the top left of the duel screen, a bar shows how far you've come: ranked movies (at least 1 duel), stable (10 duels) and reliable (30 duels).

## Automatic copy

Windows erases the data of the Microsoft Store version when you uninstall it. So this version keeps a copy of your profiles, duels and ranking in the `MooltyMovie` folder of your Documents, updated every 5 minutes and when you close it. After reinstalling, MooltyMovie offers to bring it back the first time it starts. The link with your other devices is not included, so you'll need to set it up again. If OneDrive backs up your Documents, the copy goes there too.

The other versions don't need it: uninstalling them leaves your data in place.

## One window

MooltyMovie opens only once on your PC, even if you have both the Microsoft Store version and another one: starting it again brings back the window already open. Another user of the PC can open their own.

## Updates

When it starts, MooltyMovie asks GitHub for the latest version. If there is a newer one, a message appears at the bottom of the window. "Update" downloads it while you keep playing, then "Restart" installs it and opens MooltyMovie again. "What's new" opens the page of that version and "Later" hides the message until the next start. Your duels and settings are not touched.

This check sends nothing about your movies or profiles. You can turn this off in the Settings, with "Tell me when a new version is available". Without internet, nothing is shown.

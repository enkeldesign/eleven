# Scouting a transfer target

The market orders players by the buying club’s estimate. The details show a possible level range on the 1–20 scale. Fees and wages still come from the transfer rules.

For an unfamiliar player the reference maximum error is two levels, scaled linearly from 1.45 at scouting competence 1 to 0.5 at competence 20. A uniform draw on the scouting stream (17) is fixed by the world seed, observing club and player. Reopening the screen or loading the save reproduces it. The model scales the error and range by the fraction still unknown. Clubs know their own players exactly. Range endpoints round outward for display.

## Assignments and match observations

Open a player’s details in **Market** and choose **Scout player**. Your club can watch three targets at once. The hub lists the assignments and the estimated weeks remaining. Each elapsed career week adds 25% knowledge. Stopping an assignment keeps what the club has learned. At full knowledge the market shows the known level, and the assignment stays on the hub until you stop it to free the slot.

When your club plays or simulates a fixture, each opponent who spent time on the pitch contributes another 10% knowledge for that player. An unused substitute adds nothing. Other clubs’ fixtures leave your reports alone. Assignments stop when the player joins your club or becomes unavailable, and retirement removes their report. Saved careers retain all remaining assignments and observations.

## Recruitment by AI clubs

A buyer knows its own starting XI exactly. It estimates opponents with knowledge 0.5 in the same division and 0.25 elsewhere, using the divisions for the upcoming season at the pre-season window. Both the minimum upgrade and the level-versus-fee ranking use that estimate. Sellers quote the same fees and both sides retain their wage and squad constraints.

Run `eleven-sim scouting 3` for the scouting error sample and the transfer-market tables. At seed `0x203`, the 109 AI signings averaged 14.190 at the decision and 13.622 in actual level, an overestimate of 0.568. Fees paid and received balanced to 0k. Across all contracted players outside the first club, the root-mean-square error for an unfamiliar player was 1.620 levels at competence 1 and 0.559 at competence 20. Half knowledge halved those errors. Complete knowledge removed them. These are measurements from one generated career.

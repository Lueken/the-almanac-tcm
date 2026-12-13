# Patch notes

The Almanac: Trades, Callings & Mastery.

---

## 0.6.6

- Fixed a 0.6.5 crash that disconnected players when they finished assembling a Toolsmith tool, by hand or at the workbench, with Smithing+ or Smithing++ installed. It happened when a smith above the rank that earns bonus bits had split the head on the anvil. Affected heads assemble normally now and keep their limited shatter refund. Upgrade both server and clients.
- If TCM's smithing salvage accounting fails for any other reason, it is skipped and logged once. The game action goes ahead and the shatter refund falls back to the amount from before 0.6.5.

## 0.6.5

- Grandmaster Honed weapons now use the same armor-piercing bonus on the client and server with Combat Overhaul Fork. Existing weapons pick up the fix when both sides update.
- Finished loaves and pies can earn cooking practice with A Culinary Artillery installed. Taking one loaf leaves the other loaves eligible. Liquid-output saucepan recipes, including broth, can also earn practice. The stone oven warning follows the server's configured rank.
- Brewing vessels clear previous batch warnings on replacement and resealing. Tanning in two different barrels can earn practice for both batches.
- The smith's quench modifier now reaches the game's actual shatter roll. Tools keep their stored base risk across quenches. Previously marked vanilla metal chains lose their TCM smith marks when handled so they can stack and craft again.
- Smithing+ and Smithing++ keep the smith's full rank bonus on splits. If the piece later shatters, its refund is limited to the metal still invested. For example, if two ingots cost 40 bits and splitting paid 14, the shatter can return at most 26. Wear can reduce the refund further. Finished items made before this update keep their previous salvage behavior.
- Mining meteoric iron with a pick counts toward Mining. Pushing a Cartwright's Caravan cart no longer trains Animal Handling.
- Fruit-tree grafts, berry cuttings and charcoal pits can credit the responsible player while they are offline. Charcoal yield uses the collier's saved rank. Beehive kiln firing preserves the potter's mark and credits the player who lit the fuel.
- The temporal stability ring can read the player's saved rank at login. Daily practice messages show the amount earned within the domain cap.

## 0.6.3

### The rank ladder stopped disappearing from the Callings page

Open a trade at a high rank and the facing page could come up blank except for the trade web
sitting at the bottom of it, with the ladder of ranks nowhere on the spread. Reported by Silas,
Chanka and Pun on the same morning, with screenshots that made the shape of it obvious.

The ladder was never removed and never shrank. It had been pushed onto a later page. When the
trade web would not fit underneath the last page of a trade's description, the book opened a new
page for it and put nothing else there, so everything after that slid one page further on. On a
two page spread, one page of slide is enough to carry the ladder out of sight.

The book now moves the end of the description onto that page along with the trade web, so the
page carries something. Nothing is hidden at any rank, and all six rungs still read the same at
Untrained as they do at Grandmaster.

Worth saying plainly, because it shaped the first round of guesses: this was never about reaching
Master. Pun hit it at Master III. Declaring a Great Work makes the page taller and so makes the
overflow likelier, but a long enough trade could always run out of room.

### The Great Work box no longer draws off the top of a page

When a page break landed immediately before it, the declaration box lost the margin it draws its
frame into and the top edge of the box went above the top of the page. Nobody reported this one.
It turned up while reading the page layout code for the fix above.

### Also

Turning a page is easier to find, which is the other half of the same report. That fix lives in
The Almanac: Illuminated 0.3.4, and the two are meant to be installed together.

## 0.6.2

### Dropping a worn tool no longer heals it

Since 0.6.0, offering a worn tool to a stack of anything else, which is what dropping it onto the
ground does, and what shift-clicking it across a chest does, quietly restored it to full
durability. Reported by ElectricBoots, whose Toolsmith detail gave the cause away: only the head
healed while handle and binding kept breaking, and the head's wear is exactly the part that lives
where the Almanac was looking.

The fault was in the stale-mark cleanup that 0.6.0 added for old hand-forged ingots. When the game
asks whether two stacks can merge, it asks the question through the stack already sitting in the
slot, and the cleanup judged both stacks by that one item. Ask flint whether a pickaxe has a
durability pool and flint says no, so the pickaxe's wear was cleared as meaningless, and a tool
with no recorded wear reads as new. The same motion could also wipe the wear on a loose Toolsmith
tool head. The cleanup now judges each stack by what that stack actually is, and only runs at all
when the two stacks are the same item, which is the only case that could ever merge.

Tools already healed stay healed; nothing recorded their old wear. The ingot fix this code exists
for still works as before.

---

## 0.6.1

### Loading firewood into a clay oven no longer kicks you

On a server where another mod also patches the clay oven, putting firewood in it threw an error in
the Almanac's baking credit and the server disconnected the player on the spot. Reported against
0.5.17 alongside A Culinary Artillery 2.0.0-dev.28 and Expanded Foods 2.0.0-dev.16, and still
present in 0.6.0.

The cause is how Harmony stacks patches. When a mod ahead of the Almanac takes over an oven click
and tells the game to skip the normal handling, the Almanac's look at the oven before the click is
skipped with it, but its look after the click still runs, and it had nothing to compare against.
It now steps aside when the earlier look never happened. The same gap existed in three quieter
places, the ACA saucepan, the From Golden Combs frame pull and the Primitive Survival fishing spear,
and those are closed too. Nothing else changed.

### If your server kicks with "mismatched Mods" and the same version on both sides

That message names two copies of almanactcm that carry the same version number but are not the
same file. A server that checks mod files, which FairPlayGuardian does, refuses the second copy.
Delete almanactcm from your own Mods folder and from ModsByServer, then rejoin and let the server
send you its copy. Server owners: install the ModDB zip, not a local build, so the server and
players are on the identical file.

---

## 0.6.0

**Requires The Almanac: Illuminated 0.3.2 or newer, and you want 0.3.3.** The two ship as a pair this time, and the
floor is checked at load, so a mismatched install is refused at boot with a readable line rather
than failing later when you open the book. Take 0.3.3 rather than 0.3.2: 0.3.2 shipped an unfinished book-corruption layer by accident and 0.3.3 withdraws it. TCM needs no rebuild for either.

**Smithing Plus is not required, and this page was wrong to say it was.** It was listed as a hard
requirement and never enforced as one, which a player on the mod page caught before I did. TCM
reads it through optional integration, accepts either modid (`smithingplus` or the maintained
`smithingplusplus`), and runs without either. What you lose without it is confined to Metalworking:
the rank scaled bit recovery when splitting, the forge fuel economy, part of the Grandmaster
signature, and the maker's durability bonus, which has nothing to apply it. The marks, the gating,
the quench work and every other calling are unaffected. Recommended, not required.

### Grandmaster can be reached

Practice has always stopped at Master IV. Every class, every calling, favoured or not. The rank
above it was described, drawn on the ladder, and capped at two for a lifetime, and there was no way
to get there. That is fixed, and it is the headline of this release.

At Master IV your Calling page now offers the declaration. Press once and the page states the
price: which of your Great Works are already spent, by name, and how many remain after this one.
Press again and it is done, permanently. Saying no costs nothing and the offer waits.

The choice is deliberately plain. No commission, no quest, no errand. You have gone as far as
practice carries and the last step is a decision you make about who you are on this server. The
earning of it, the proofs and the ceremony, belongs to Charter when that mod lands; base TCM keeps
only the choice, and that split is what let the rest of this release happen.

A declaration is announced to the whole server. Two per lifetime is a small number and a
Grandmaster nobody knows about cannot be sought out for the work only they can do. Server owners
who would rather keep it quiet can switch the announcement off in global.json; the player who
declared is told either way.

### Marked goods stack, sell and turn in like plain ones

A maker's mark is stored on the item, and Vintage Story treats everything stored on an item as part
of what the item IS. Two otherwise identical goods that disagree on any of it are two different
things. That one fact was behind five reports that read as five unrelated bugs.

Pounder caps forged at Journeyman I would not stack with ones forged at Journeyman II. Knitted
wool refused to sit with loom woven. Worst of it: a TCM marked bronze pick was refused by the
Resonance Archives turn in, which blocks a vanilla story arc outright, because the quest matcher
tests that the pick you hand over carries nothing extra.

Eight more families of mark now travel the way the food marks already did. They stack, they sell,
they satisfy recipes, and they turn in. When a marked batch merges with an unmarked one the result
goes plain, and when two equal marks merge the mark survives, which is the same rule the quern has
always followed.

### Hand forged ingots stack again

This one was reported on the mod page months ago and the cause turned out to be a single number we
were writing ourselves.

The mark used to stamp a durability value onto anything it touched. On a tool that is correct. On
an ingot, which has no durability at all, the game still answers the question with a 1, and we
wrote that 1 down. Durability is real wear, not a label, so it can never be ignored for stacking
the way a maker's name can. One invisible integer is why hand forged iron would not pool with iron
off the swage table or the helve hammer, and it was quietly doing the same to plain vanilla
toolheads.

Nothing writes it now unless the thing can actually wear. Ingots already sitting in your chests
heal themselves the first time you handle them, so no cleanup is needed.

### Tools stop being born worn, and re-stamping stops repairing them

The maker's bonus raises a tool's maximum durability. The number it is currently at is stored
separately, so the moment the maximum went up the stored figure was out of date by exactly the
bonus, and a fresh Journeyman tool read 5000 of 5250 before its first swing.

Both places that stamp a mark now carry the stored figure across by the same factor the maximum
moved. The old behaviour filled the tool to full instead, which also meant a worn head passing back
through a re-stamp came out repaired for free. Nobody had reported that one yet.

### Quenching answers to the hand that did it

Metalworking has always cut your quench shatter chance as you rank up, and for a great many smiths
it was doing nothing at all.

The reduction only applied when the piece was in your own inventory. Quench a piece sitting on the
anvil, in ground storage, or on the floor, which is how most people actually work, and the mod did
not know whose hands it was, so the roll ran at vanilla odds, the quench taught you nothing, and
nothing was written to the log. Three symptoms, one cause, and it cost at least one smith a good
deal of iron.

The piece is now traced to its smith three ways: your inventory first, then the mark already on the
work, then the nearest hand within a few blocks for unsigned pieces. Every roll is logged with the
vanilla chance, your factor and the result, so a shatter can be told apart from a mechanic that
is not firing.

The tooltip also stopped lying. It had been printing vanilla's odds, which was honest while the
reduction was broken and became wrong the moment it worked. It now shows your own figure beside the
base one.

### Casting is paid by the metal, not by the mold

A completed cast paid the same whether it took a hundred units or four hundred. It now scales with
what the mold actually holds. A hundred unit mold pays exactly what it always did, so nobody's rate
moves except the people pouring the big ones, who were being short changed.

### Master IV stops quoting a number you cannot reach

The Calling page told a Master IV smith they were 1760 from Grandmaster. No amount of work delivers
that, because practice ends at Master IV and the rank past it is declared. It was a grind target
painted on a wall. Master IV now reads as the height of practice, and its bar is full, in all four
places the book reports standing.

### For server owners

TCM checks its own domain config at boot and warns when a calling's M value, the number of verbs a
day's learning is spread across, does not match the verbs that calling can actually reach on the
installed mod set. A mismatch silently caps how much of a day anyone can bank, and it was
previously invisible. The check only reads and reports; it changes nothing.

---

## 0.5.17

### The Callings page opens again

0.5.16 crashed the client the moment you clicked Callings in the Almanac. Not a slow page or a
blemish: the game closed. Anyone who opened that tab lost their session. This release is that one
fix and nothing else.

What happened is worth writing down because nothing about it looked wrong. The Almanac reads its
two serif font names from Illuminated. Those names used to be constants, and a constant is copied
into the reader at build time rather than looked up when the page is drawn. Illuminated later
turned them into live lookups so the book could switch to mark-capable fonts. That is a fine change
on its own, but it means anything built against the newer Illuminated goes looking for a lookup
that the Illuminated you actually have does not carry, and the page dies on the spot rather than
falling back to a plain font.

The Almanac was built against a newer Illuminated than the one that shipped. Both were numbered
0.3.1, so there was no version mismatch to notice, no warning at build time, and no error in any
log until a player clicked the tab. 0.5.17 is built against the Illuminated that is actually out,
and the Almanac now carries a pinned copy of it so a sibling build can never quietly substitute
itself again.

Nothing else changed. Every 0.5.16 fix is still here, including the one players confirmed the same
morning: repeat kills of the same creature now pay.

### If you are updating from 0.5.15

0.5.16 and 0.5.17 are the same release for your purposes. Follow the 0.5.16 operator notes below,
including the config steps. If you already updated to 0.5.16 and did those steps, you have nothing
further to do: drop 0.5.17 in and restart.

---

## 0.5.16

**Superseded by 0.5.17. Do not install this version.** It shipped on 2026-10-09 and was withdrawn
the same day: opening the Callings tab crashed the client. 0.5.17 is this release entire plus that
one fix, so everything described below is what you get when you install 0.5.17.

The release was held back for a while before it went out, because the Almanac is required on the
client and every version costs every player an update. The notes below were written as the work
landed so nothing was lost.

### Server operators: read this before you update

This release changes values the config updater **cannot** reach on its own. Two trades, Animal
Handling and Fishing, now count a different number of kinds of work, and that number is only
ever read from your existing config file. Update without doing this and those two trades keep
the old arithmetic, silently, with nothing in the log to tell you.

In order, and do not skip the backup:

1. **Stop the server.**
2. **Back up `ModConfig/almanactcm/` somewhere safe.** Copy the whole folder. If you have tuned
   anything at all, this copy is the only record of it.
3. **Update the mod.**
4. **Delete the files inside `ModConfig/almanactcm/`** and start the server. They rebuild from
   the new defaults on boot, correct and complete.
5. **Stop the server again, and put your own tweaks back** by hand, reading them out of the
   backup from step 2 and writing them into the freshly generated files. Do not copy the old
   files over the new ones; that puts the old arithmetic straight back.
6. **Start the server.** Now the changes are live.

A new install needs none of this. A single-player world needs none of this.

Changing nothing but those two numbers also works, if you would rather keep every tweak and
touch nothing else: write `"M": 4` into `ANI.json` and `"M": 2` into `FIS.json`, then restart.
Everything else in this release merges itself.

**Four ways to be paid for work you did not do, all closed.** An empty fruit press paid for being
screwed down. So did setting an empty bucket under one. A cooked pie put back in the oven and
pulled straight out paid baking again, at double rate, because a pie takes the whole oven and the
credit is sized for that. Knitting needles paid a full garment if you let go of the button before
the garment existed, and kept the twine. And a quern walled in on all four sides, with something
in the output slot it could not stack onto, paid for grinding the same item over and over without
ever consuming it.

They are four reports, but they were one mistake made four times: I was paying for the
interaction instead of the work. The press now pays for juice that actually came out of the mash.
The oven pays once per bake, and knows the difference between a loaf it baked and a loaf you
carried back in. The needles pay when the twine leaves your hand, which is the one moment cloth
exists. The quern pays when the input is actually consumed. None of this touches honest work: if
you did the thing, the numbers are exactly what they were.

Thanks to **RazorTank** for the press and the needles, **itty bitty gamer goblin** for the pie,
and **razortank** for the riftbloom grind.

**Peeking into someone else's pot no longer takes their cooking credit.** This one deserves a
plain apology. A firepit remembered whoever touched it last, and the meal paid that person when
it finished, so anyone who opened a pot to look at a cooking meal quietly became the cook. People
set pots before bed and woke up with nothing. While a pit is burning with a raw meal in it, the
cook of record is now fixed and cannot be taken. A cold or empty pit still changes hands
normally, so swapping pots and relighting is unaffected.

Reported by **yaro**, reproduced overnight by **itty bitty gamer goblin**, and raised about a
month earlier by **LauCaRo**, which means it stood for a month after someone told me. Sorry.

**Clearing a room in a temporal storm pays for the whole room now.** Kills were keyed by creature
type and rough location with no sense of time, so the second drifter of a kind near the first one
read as the same kill and paid nothing. Chanka slaughtered about six, got nine points, then zero
for the rest of a storm. Every corpse is now its own event, and repetition is handled by the same
honest curve that governs foraging and knapping instead: the first twelve of a species each day
pay in full, then the curve eases in. Temporal and Arcana shares taper along with the melee or
ranged credit that earned them, so the whole thing stays in step.

This is also why Temporal XP sometimes appeared in chat and never reached the book. Chat was
telling the truth about the first kill and the repeat rule was eating the rest. Two reports, one
bug, seen from two sides.

Thanks **The.Lord.Chanka**, **Pin** and **Pun**, and **zaelesh** for the Temporal half.

**Pouring a smelter down a channel into casting sand pays like pouring by hand.** It paid nothing
at all. Tapping a smelter onto a mold worked; tapping it onto a CHANNEL, which is how anyone
actually runs a casting floor, filled every mold on the run through a path my credit never
watched. Pin poured twelve hundred units of copper and got zero. Chanka had always been paid,
because Chanka poured by hand. Both were telling the truth. Fixed at the one place every pour
goes through, so channel and hand are the same work now.

**Three crafts that paid nothing now pay.** Making fixed riftbloom paid nothing after the first
one, because the Almanac watched for the pot to change and the bloom's own pot is already its
dirtied form, so a second batch in the claimed pot read as nothing having happened. Rustic
compounds in the Thaumic Foundry paid nothing on long unattended runs, because the foundry
restarts its own recipe off the tablet still in the slot and kept minting across server restarts
with no owner remembered; the owner is written to the save now. And a Master's loom was dropping
its thrift bonus into a weaving input slot instead of the cloth output, which is to say it was
quietly handing out free twine instead of the bonus it advertised.

Thanks **razortank** for the riftbloom, **Zaelesh** for the compounds, and **ComitatensSaxoni**
and **Silas** for the loom thread that led to the slot.

**Five trades now pay the right calling.** All the same complaint: the work was credited to the
wrong book.

- Everything you craft from the Marginalia's alchemy is Alchemy now, and none of it is Cooking.
  Settling draughts paid the kitchen. A steeped descent draught paid nothing whatsoever. Simmering
  a flask over a fire is the alchemist's work no matter what the fire thinks it is doing.
- Feeding an animal is Animal Handling, not Farming and Husbandry. The whole verb moved, including
  the trough efficiency your rank buys, at exactly the numbers it had. A day's feeding banks what
  it always banked, in a different book.
- Grinding limestone is Masonry. It paid Farming and Cooking, which is what happens when the quern
  assumes everything in it is food. Chalk and marble go the same way. Salt still pays the kitchen,
  because salt is the kitchen's business.
- Breaking an ancient monolith is Arcana. It paid Mining, because underneath the monolith is
  technically an ore block, and a pickaxe swing at a thing that hums is not prospecting.
- Sewing a bag or a pack is Tailoring. Modular backpacks, quivers and sheaths paid nothing because
  the Almanac only recognised clothing. Anything stitched from cloth or hide counts now, scaled by
  how much went into it. A woven reed basket still pays nothing, because that is not the tailor's
  craft.

Thanks **razortank** for the draughts, **yaro** for the feeding, **grey_chanticleer** for the
limestone, **Silas** for the monolith, and **Pun** for the bags.

**Riding pays Animal Handling, and only for ground you actually cover.** Pin asked for this a
while ago and I sat on it, because the obvious version of it is a weight on the W key with the
horse's nose in a corner. So it pays by distance instead: the saddle teaches you for every fifty
blocks you genuinely travel, and a horse pressed against a wall travels nowhere and teaches
nothing. No failure model needed; the world already refuses the trick. Teleports and lag snaps
pay zero. Only the rider holding the reins earns, so a passenger in a cart is cargo.

Mounts from the Jaunt family are not covered yet. They ride through their own machinery and I
have not read it.

**Your config files explain themselves now.** Two hundred and seventy five tuning values across
twenty two trades, and the only explanation lived in my source code. Every generated config now
carries a plain-language line for every value it contains, rebuilt from the code on each load so
it cannot drift, and restored if you delete it. Thalius asked what in the config disables the
panning whisper; the real problem was that the answer was unfindable.

While answering that: setting the panning whisper chance to zero now actually silences it, and
the Master's bore depth readout has rank levers instead of a hardcoded number. Neither changes
anything at shipped values.

**A marked crock keeps its mark when you put food in it.** Brick reported through Thalius that a
crock marked by a good potter went back to being an ordinary crock the moment food went inside,
and that is precisely what was happening. Filling a crock does not fill the one in your hand;
the game builds a fresh crock, moves the food into that, and hands it to you, and every mark the
old one carried went in the bin. Filling a crock already sitting on the ground went the same way
by a different route.

This was worse than a missing label. The whole point of the mark is that a good potter's crock
keeps food longer, and that bonus only ever applies to a crock with food in it, so the mark was
being destroyed at the exact moment it first did anything. Marked crocks have been ordinary
crocks in practice for as long as the mark has existed. Both routes now carry the mark across.

Crocks you have already filled have no mark left to restore and will stay plain. Sorry. Fill a
fresh one.

**A trade's first page measures itself now.** Every other page in a calling measures itself and
breaks where it has to; the first one, the page with the trade's name and its account on it, was
the one page that never did. It was assembled and handed to the book at whatever height it came
to. Eight of the twenty-two trades carry two blocks the other fourteen do not, the list of the
work and the tip, which is most of a page on its own, and the lines above the prose grow with
your rank besides. Now it pages like the rest, with the partner callings staying pinned to the
foot of the last leaf.

Honest about this one: it is a guard, not a cure for something seen since. Foraging was reported
spilling past the leaf, and foraging reads clean here. The report came from a client whose book
was missing its fonts, which measures wider than the real type does, and that is the better
explanation for what was seen. A page that already fit is untouched either way.

**Fishing pays half again as much from the first catch.** Dr Wrights reported fishing paying far
too little for what a rank costs, and he was right, but it was not the rates. A trade's daily
value is split across the kinds of work in it, and Fishing split four ways while most people fish
one way: with a rod. Spearing, running traps and dressing the catch are each a separate kind of
work, so an angler who only angled hit a ceiling at a third of a day and could not reach the rest
by fishing at all. Fishing now splits two ways instead of three. A rod angler banks half again as
much for the same catch, from the very first one, and reaches Novice I in about three days of
fishing where it used to take four and a half.

Front-loaded deliberately. Fishing is a passive wait with a couple of clicks in it, so the reward
has to arrive early or the wait reads as nothing happening. The bite rate is untouched; what
changed is what a bite is worth.

The same arithmetic was quietly worse on servers without Primitive Survival, where three of the
four kinds of fishing do not exist at all and an angler was capped at a third of a day with no
route to the rest. Fishing now counts the work a pack can actually reach and splits across that.

Server operators: this is a config value the updater cannot reach, the same as panning's in
0.5.15. A new install gets it right. An existing server needs `"M": 2` written into
`ModConfig/almanactcm/FIS.json` by hand, or fishing stays where it was.

**A sentence on the Melee page reads properly now.** It said "This trade is read and defense",
which is two different kinds of word pretending to be a pair. Pin caught it. It reads "the read
and the defense" now, which is what it was always trying to say.

**Also, quieter.** A powered helve hammer was writing a diagnostic line to the server log on every
strike, several a second, recording work that was then thrown away unread. Thirteen releases old.
Gone.

Server operators: this release adds values to `ANI.json` (feeding, riding and their levers),
removes the feeding row from `FAR.json`, and adds two kill-repeat values to `MEL.json`. New
installs get all of it. The alchemy half of the Marginalia change ships in that mod, not this one,
so both need updating for draughts to pay Alchemy.

---

## 0.5.15 (2026-10-06)

**"Repeated, nothing new learned." It had not been repeated.** Forge two knives back to back and
the second paid nothing. Spin twenty thread on the wheel and the chat logged one in ten. Pour
twice into the same mold and the second pour was free work. None of that was the daily curve
doing its job, and I want to be plain about it: it was a guard I wrote to stop place-and-break
farming, keyed too coarsely, catching honest batch production instead. The anvil's context was
the recipe and the anvil, with no sense of time at all, so a second knife inside ninety seconds
looked identical to the first one. The mold's context was the mold position alone, so a second
pour read as the same pour whatever the metal. The wheel and loom bucketed by the minute, so a
machine cycling faster than a minute could only ever earn once a minute and every cycle in
between banked exactly zero.

Every one of those now registers. The anvil and the mold pay in full, every finished piece,
because an anvil is not a machine and a second knife is real work; the metal cost and the daily
curve were always governor enough. The wheel and the loom pay for every cycle at half the hand
rate, which is the rule people have been telling each other on the server for weeks and the rule
the code never actually implemented. You choose convenience for less practice, not for none.

The held spindle was caught in the same net and I had not noticed. Drawing twine off a spindle in
your hand shared the wheel's per-minute throttle purely by accident of how the code was
organised. A spindle is a tool, not a station. It pays in full now.

Two machines people asked about, answered rather than changed. The panning machine earns nothing
because it has never been wired for practice at all, which is a decision still to make and not a
bug. And the quern was already right: a windmill-driven quern earns nothing on purpose, because
nobody is attending it. That is the rule the rest of this follows. An attended machine is a
discount. An unattended machine is zero.

Thanks to **Pun** for the spinning-wheel log that started this, **Silas** for stating the
intended rule long before the code agreed with him, **ComitatensSaxoni** for the loom and the
batch-processing argument, and **The.Lord.Chanka** for the knives and for putting it better than I
did: fear not the person who does 10,000 actions once, but one action 10,000 times.

**Steady work pays a steady wage in nine more trades.** 0.5.14 put a floor under the sawyer. The
same fading tail was under mining, quarrying, panning, prospecting, hunting, butchery, tanning,
stone dressing, melee, blocking, remedies, clayforming, foraging and angling, and I only fixed
the one that got reported. The sixtieth stone block of a day paid 0.14. It pays half a point now,
and keeps paying half a point until the day's mining is genuinely full, and then the Almanac says
so once instead of counting slivers at you. Sixty blocks used to bank 18.2 and now banks 30.6. A
hundred blocks banks the day's whole value, where two hundred blocks used to fall short of it.
You end up with more for less swinging, which was the point.

Farming, cooking and tailoring keep the old curve deliberately. They were never the complaint.

**Panning and prospecting could not fill a day.** Not slowly. Could not. A domain's daily value
splits across the kinds of work in it, and panning was set to split three ways while owning only
two verbs, so a panner who panned and prospected perfectly from dawn to dark was capped at two
thirds of a day and the last third was unreachable by any route. My arithmetic, live since the
domain shipped. Both verbs now saturate against half a day each, which fills the day and also
widens the window before the curve bites, so a riverbank session reads like a session instead of
two blocks of gravel and a shrug.

Server operators: this one is a config value the updater cannot reach, same as the cooking
ladder in 0.5.8. A new install gets it right. An existing server needs `"M": 2` written into
`ModConfig/almanactcm/PAN.json` by hand, or panning stays capped.

**Foraging stopped punishing you for picking more than four of a plant.** Four of a species a day
paid in full and the fifth fell off a cliff, which meant filling a day's foraging took about
twenty different species, which is not foraging, it is shopping. Twelve now, with a far gentler
slope after. The curve exists to kill the plant-and-break sapling loop, and it still does, because
that loop is one species. Picking a patch of mushrooms is not that and should never have been
priced like it.

**The first animal of the day matters again.** Hunting paid out so flatly that filling a day meant
emptying a valley. The curve front-loads properly now: the first animal pays 8.3 where it paid
3.9, and four to six animals is most of a day's hunting, which is a hunting trip. yaro raised the
worry that the old pacing rewarded clearing the map, and he was right, and this is the shape he,
**Pun** and **RazorTank** all independently asked for.

Everything in this release came out of reading every XP comment on The Quire back to July
alongside the reports from Thalius' Frostbound, and checking the engine against them instead of
against my memory of it. Most of the reports were right. Twice they were right about something I
had wrong.

---

## 0.5.14 (2026-09-26)

**"Your maximum mana has increased." No it hadn't.** With Arcana installed, mana growth comes
from your Arcana rank, settling at the boundary like every other calling. But Rustbound Magic's
own casting-experience counter could still trip its level-up in the moment between two of the
Almanac's bookkeeping passes, announce the increase, and have it immediately taken back. If you
cast in bursts at a small pool, you heard that message a lot, and the bar never moved, because
the message was wrong, not the bar. The false level-up no longer fires at all. Your pool still
grows the real way: rank up Arcana, wake up larger.

**The straw dummy is a training dummy now, on purpose.** Players found that beating a straw
dummy to death paid combat practice like killing a wolf, so training meant destroying your own
equipment and building another. Inverted, and made a real mechanic: every landed hit on a dummy
now pays melee or ranged practice, at half rate while Untrained and fading to nothing by
Apprentice, because straw teaches a beginner footwork and cannot teach what a live opponent
teaches. About thirty drilled hits a morning pay in full, then the day's drill is done. Killing
the dummy pays nothing at all anymore; keep it standing and the training yard becomes something a
settlement builds once. When you have outgrown it and swing anyway, the Almanac tells you, once a
day: the straw has nothing left to teach you.

Credit to yaro and LauCaRo for framing it as a feature instead of an exploit.

**Steady work now pays a steady wage.** Sawing, chopping, hewing and pounding pay generously at
the start of a day and less for each repeat. That is the Almanac working as intended, but on a
real build day the numbers trailed into homeopathy: by the thirtieth log a saw cut paid a fifth
of a point, and a slab build saws far past thirty. The falling curve now stops falling at half a
point. From about the fifteenth log the work pays a flat 0.5 until the day's sawing is full, and
then the Almanac says so, once ("today's sawing is settled, tomorrow will teach more") instead of
counting ever-smaller slivers at you. The full day lands around the 37th log and is slightly
larger than before, because the floor actually reaches the ceiling the old curve only crept
toward. Felling and planting are untouched; their pacing was never the complaint.

**What finishes while you sleep still pays.** Reported from ModDB by Brick, precisely: three pit
kilns lit before logging out, finished overnight, paid nothing, because the credit was handed to
the igniter at burn completion, and an offline player has no hands. That was a deliberate early
design, and it was wrong at scale: kilns and charcoal pits are long burns, finishing offline is
the normal case on a server, and nobody should set kitchen timers to collect what they already
earned. Now the credit is written into your ledger anyway and settles the moment you next log in,
exactly as if you had been standing there. Five verbs carried the fault and all five are fixed:
pit-kiln firing, charcoal-pit burning, animal births, the alchemist's cauldron and reaction
vessel, and the foundry.

**Stonebound rubble no longer pays prospecting for plain digging.** 0.5.13 promised a
prospecting bonus only when a rubble layer's loot roll actually turned up a mineral, and paid it
on essentially every layer instead: the proc detector counted every dropped item, and every layer
drops its routine stone and spoil as items. Verified against Stonebound's own drop tables, the
routine drops are exclusively the stone and spoil families and every chance-gated entry is an
ore, so the detector now ignores stone and spoil and prospecting fires only when the ground
genuinely answered. Plain rubble digging pays mining alone, as ruled. Thanks to yaro for catching
the gap between the patch note and the numbers, again.

**Masonry pays like the trade it is.** Two changes for the mason. Chisel work banks double per
block: carving pays once per block per minute, the slowest practice in the book, and at the old
rate a detailed carve read like no practice at all. And slab dressing was quietly eating most of
a working dresser's grants: pull ten granite bricks from a slab inside a minute and nine paid
nothing. Dressing now pays per slab and per output at a working pace, about what a miner earns at
the face. What did not change: placing stone still pays nothing. Building-as-practice was
masonry's first design and it was dropped on purpose, because place-and-break is the sapling farm
in stone. The mason's verbs are the quarry, the mortar and the chisel.

Thanks to **Silas** for all three reports this release: the phantom mana message, the sawyer's
falling numbers, and the mason's thin ledger, and for asking whether the mana was the 3am tick
or a bug. It was both: the growth really does land at the boundary, and the message really was
wrong.

**Server keepers:** four new WOO `Bonus` knobs (`sawingFloorPerRaw`, `hewingFloorPerRaw`,
`poundingFloorPerRaw` at 0.125; `choppingFloorPerRaw` at 0.1667. The floor is banked-per-raw, so
each works out to 0.5 per act at shipped raws; 0 disables and restores the old curve, and the
same suffix works on any technique in any domain). MAS `chisel` raw goes 1 to 2 in `Techniques`.
All of it self-merges; hand-tuned rows are preserved; no config deletion.

---

## 0.5.13 (2026-09-21)

The pan finds its voice.

**The wash speaks.** Since 0.5, a practiced panner's washes have quietly favoured the ores that
actually lie beneath them. That was the design, and it had a flaw a sharp reader found in the
Almanac's own pages: below Master the effect is subtle enough that you could not feel it working.
The rung said the pan stops being blind, and nothing you could see ever changed.

Now the wash tells you. From Apprentice I, panning above ground that carries ore will sometimes
say so in one line: the wash carries a trace of copper. No numbers, no chunk readout, no
direction; measuring stays the prospecting pick's work. The whisper never invents anything. Every
ore it names is genuinely in the ground below you. Below Master the voice is faint and sometimes
names a lesser presence instead of the strongest, which is the same wavering signal the trace
itself has always had, made audible. A Master hears it plain.

**And the ground is what it reads.** The trace, and the whisper with it, are read from the ground
beneath the wash, never from the material in the pan. Gravel hauled from elsewhere pans the ground
it stands on. That has always been how it worked; now the Almanac says so, so nobody has to guess.

Thanks to **ComitatensSaxoni** for reading the moon runes closely enough to catch the gap between
what they promised and what the pan delivered.

**The ground says nay.** One server found a forager who never foraged: plant a field of tree
seeds, break the saplings as they sprout, collect the saplings the breaking drops, plant them
again. Thirty points a day, and never once out of sight of his own fence. A broken sapling was
being counted as a wild find, and since breaking one hands the sapling back, the loop cost
nothing but patience.

Gathering now tires of repetition. The first four of a species each day pay in full, exactly as
before. The fifth pays a tenth. The seventh, a thousandth. By the tenth the day's takings from
that plant are one millionth of a point, which is the Almanac's way of saying it saw what you
did. Tomorrow the plant pays fresh again.

Nobody ranging is touched by this. Finding a species for the first time still pays its full
four-fold bonus, a real circuit through varied country earns what it always earned, and picking a
handful of anything is free of the decay entirely. The only play that dies is standing in one
spot doing the same thing three hundred times, and that was never foraging.

Thanks to **Thalius** of the Frostbound server, whose habit of watching how players game a system
is worth more than any test suite.

**The flint says nay too.** The same watchers found miners who never mined: knap a parade of
items nobody wants, every day, straight into the trash, and Mining climbs. Rotating what you
knapped dodged the repeat guard entirely. Knapping now follows the same rule as gathering: the
first eight pieces a day pay in full, a genuine day-one kit's worth, and past that the curve
falls away to nothing. Tomorrow your hands are fresh.

And each piece is worth a quarter of what it was. Flint is free and ore is not, and the numbers
had those backwards: a two-minute knapping ration used to bank what twenty ore blocks banked. A
day's knapping is now worth about half a real session at the face, which is what a day-one craft
should be next to the thing it exists to bootstrap. Knapping starts the ladder; mining climbs it.

**And the workbench.** Craft a stone tool, take it apart, craft it again: the parts come back,
the practice kept coming. Assembly now tires the same way across the grid, the bench and the
in-hand fitting alike, four tools a day at full and then the nay, so swapping where you do the
looping buys nothing. Nobody outfitting themselves or a friend will ever notice; nobody
assembling the same axe forty times was learning anything.

**Wilderlands Stonebound, wired.** For servers running Thalius' Stonebound: working a rubble
layer down with pick or shovel now pays Mining, a quarter of a clean block's swing per layer, so
the four layers make the block whole. When a layer's loot roll actually turns something up, that
is the ground answering, and reading the answer pays a Prospecting bonus on top. And a note for
spoil panners: the pan never cared what was in it, so panning spoil has been paying Panning
practice all along, placer trace, grave-sifter and all. Now the whole chain pays end to end.

**Logging back in no longer looks like it ate your day.** Reported from a server that kicks
idlers: get kicked, log back in, and the day's practice appears to be gone. It never was. The
day's work is kept on the server and settles at the boundary exactly as if you had never left.
But the bars the Callings book shows you were replayed without the day's pencil wash on every
relog, so the progress LOOKED wiped until your next act of practice repainted it. The wash now
comes back the moment you do. If you ever saw this and shrugged, check your ranks: the morning
after, the practice was always there.

Server keepers: five more `Bonus` knobs, all self-merging: `knapRepeatFree` (8),
`knapRepeatDecay` (0.1), `assemblyRepeatFree` (4), `assemblyRepeatDecay` (0.1) under their
domains, and `rubbleLayerFraction` (0.25) under Mining. The Stonebound wiring activates only
when `wstonebound` is loaded and costs nothing when it is not.

Server keepers: two new Foraging `Bonus` knobs, `gatherRepeatFree` (4, full-pay breaks per
species per day) and `gatherRepeatDecay` (0.1, the per-break multiplier past it). Both merge on
their own. Harvesting, tapping and sap collection are untouched; their regrowth clocks already
pace them.

Server keepers: two new PAN `Bonus` knobs, `panWhisperChance` (0.25, chance per trace-eligible
wash under a fixed 20-second per-player cooldown) and `panWhisperMinFactor` (0.05, how much ore
the ground must carry before it is worth a word). Both merge on their own; no config deletion.

---

## 0.5.12 (2026-09-19)

The potter is paid for the pot.

**A big piece is worth a big piece.** Until now every finished clay form banked the same
practice. An oil lamp is 47 voxels of work; a storage vessel is 924. Both paid exactly the
same, so the fastest way to learn pottery was to make the smallest thing you could think of,
over and over, and never build anything. Clayforming practice now scales with the voxels the
recipe actually asks you to place. A claypot, the reference piece, pays what it paid
yesterday. A lamp pays less than that. A storage vessel pays about five times it.

**And four bowls are four bowls.** Vanilla ships recipes that make four of a thing at once,
and they used to be a trap: the four-bowl pattern is exactly the four single-bowl patterns
laid end to end, same clay, same clicks, and it paid a quarter as much. Anyone who noticed
went back to making them one at a time. Because the new scaling is straight-line rather than
curved, the two paths now come out identical to the decimal. Make them however you like.

**One kiln of four is one kiln of four.** Pit firing granted once per burn no matter what was
in it, which was meant to stop a full load farming practice, and instead quietly taught the
opposite lesson: four kilns holding one piece each paid nearly twice what one kiln holding
four paid. People were building rows of single-piece kilns, and they were right to. Firing is
now credited per piece that actually came out fired. Splitting a load buys you nothing, and a
full kiln finally banks what the split used to.

Nobody who was playing straight loses anything here. The four-at-once recipes and the full
kiln both go up. What goes down is the reward for doing the tedious thing, which is the only
thing this release is trying to take away.

Thanks to yaro for the report and to Thalius' Frostbound server for finding both holes.

**What Rustbound Magic put in the world now teaches the school that studies it.** Elementals and
rust watchers paid a swordsman and paid an archer, and taught a mage nothing, which was strange
for the one kind of creature in the world that is made of the thing Arcana is about. They now pay
Arcana too, half beside your full melee or ranged practice, exactly the way a drifter has always
paid Temporal Attunement. Seven creatures carry it: the six elementals and the watcher. The
greater three, the colossus, the titan and that sentinel, are worth double, because a sentinel has
five hundred hit points and a ravager has ten and it would be silly to pay them the same.

Your own summons are not quarry. They never should have been.

Server keepers: new technique `ARC/arcanekill` (`Raw 3, K 20`) and one `Bonus` knob,
`arcaneKillGreaterMul` (2.0). Both merge on their own, no config deletion. Arcana's breadth target
stays at 5, so the extra technique does not lengthen anyone's day.

**Fixed: ingots would not stack, and neither would nails, rods or plate.** The Maker's Mark
writes its maker, its rank and its quality onto the piece, and in Vintage Story those are part of
what makes one stack the same as another, so a marked ingot and a plain one sit in two slots
forever. Nothing was checking what it marked. The game has two smithing recipes that produce an
ingot, iron from a bloom and steel from blister steel, so any smith at Journeyman or above has
been quietly making ingots that refuse their own kind. It looked random because finishing one
also marked every matching stack in your bag.

The mark now lands only on things that can hold it: something with a durability pool, or a part
that becomes something with one. A head, a blade, a tool, a weapon, a piece of armour, all marked
exactly as before, including on servers with no Toolsmith and no Smithing Plus. An ingot is not a
piece, it is the bar everyone makes, and it stacks again.

Two exceptions worth knowing about, because they will look inconsistent otherwise: shield hoops
and shield bosses keep their mark, since a shield is a real thing that wears out and its maker's
hand is genuinely in those. They stack in eights, so if you forge hoops for buckets you will still
see them separate.

Thanks to **Elitephoenix** for the report, and for noticing it was the stacking rather than the
bonus that was the problem.

**Fixed: you could kill your own summoned companion for combat practice.** The ownership fence
checked the four vanilla markers, and Rustbound Magic records its companions and familiars under
its own, so a summoned skeleton warrior read as a wild hostile all the way to the ledger. It
reads as somebody's minion now, which also means the Hunting ledger stops counting it. This bug
predates the Arcana work; it was found while wiring it, and it would have turned into a genuine
farm the moment Arcana started paying for the same corpse.

Server keepers: three new POT `Bonus` knobs, `clayformVoxelReference` (150),
`clayformVoxelMin` (0.25) and `clayformVoxelMax` (5.0). The reference is the voxel count that
pays the configured raw unchanged; raise it to make pottery slower across the board, lower it
to make it faster, and the two clamps catch modded recipes at the extremes. `Bonus` takes part
in the three-way merge, so these arrive on their own. No config deletion is needed for this
release, and if you skipped the 0.5.11 deletion its notice below still stands.

---

## 0.5.11 (2026-09-16)

Clayforming opens its hands, the dark calls you back, and the Almanac stops depending on
anyone else's mod to load at all.

> ### Server keepers: delete `ModConfig/almanactcm/` before you start on this one.
>
> The shipped defaults changed in ways that **cannot reach an existing config**. Only
> `Techniques` and `Bonus` take part in the three-way merge; `TierTotals`, `M`, the affinity grid
> and the yield table do not, so a world that has booted once keeps its old copies of those
> forever, and the headline change of this release simply never arrives.
>
> What is stale in an existing config:
> - **the ladders**, which are doubled here, so mastery keeps its old pace
> - **Tailoring's breadth**, which stays at 3 and keeps the wheel-and-loom ceiling this release
>   exists to lift
> - **Alchemy's technique count**, stuck at 2 against its three techniques
> - **two affinity entries**, archivist/Arcana and florist/Beekeeping, which read zero
>
> **Your ranks are safe.** Progress stores the LEVEL you reached and the practice banked inside
> it; the ladder length is only ever read to work out what the NEXT level costs. Nobody is demoted
> by this, and nobody loses banked practice. The climb ahead of you lengthens, the climb behind
> you does not change.
>
> **If you have hand-tuned anything**, the file tells you what: compare `Techniques` against
> `ShippedTechniqueBaseline` and `Bonus` against `ShippedBonusBaseline` in each domain file, and
> anything that differs is yours. Copy those values out, delete the folder, and put them back
> after first boot. Tuned values in those two sections survive an ordinary update untouched, so
> this only matters if you delete.

**The wide clay strokes are open to everyone, and rank buys precision instead.** Until now
the 2x2 and 3x3 clayforming strokes were refused outright below Apprentice I and
Journeyman I. That gate is gone. Every stroke works at every rank, and what climbing buys
has changed shape: an untrained wide stroke is blunt, filling its whole footprint the way
vanilla always has, spilling clay into cells the piece never asked for. A practiced one is
clean. From Apprentice I the 2x2, and from Journeyman I the 3x3, place only the voxels the
recipe wants and skip the rest, so a wall stays a wall and a hollow stays hollow.

**Removal learned the same manners.** A clean wide sweep lifts only what the piece does
not want, clearing scattered clay without touching the shape underneath. A blunt one takes
whatever sits in its path, exactly as before, and since removed clay is always returned to
the count, a blunt sweep was never a real risk anyway, only more clicks. The 1x1 stroke is
precise at every rank, as it always was, and the duplicate stroke keeps its existing
ladder.

**No potter is ever below vanilla at the wheel-less bench.** Blunt is vanilla, unchanged.
The untrained penalty stays where it has always lived: in the vessel itself, which seals
imperfectly until Novice, and in the slower duplicate stroke. Everything above Novice is
now reward rather than restriction. This came out of player feedback that the old locks
made early clayforming slower without making it more interesting, and the numbers agreed:
on a hollow vessel's walls a wide stroke cannot be used safely at all, so the lock was
withholding a tool that would then have had its mess picked back out voxel by voxel.

Server keepers: the two config entries keep their names and defaults
(`Place2x2GatePOTLevel` 5, `Place3x3GatePOTLevel` 9). Each now names the level where that
stroke turns clean rather than the level where it stops being refused, and 0 makes the
stroke clean from the start.

**The Smelter's Yard and The Tall Fires follow Industrial Story now.** Both chapters
document Industrial Story's machines, and both were visible to every reader whether or not
that mod was installed, one of them as a shelf of section titles above a promise that
could never fill. They now gate on industrialstory, the way Arcana has always gated on
Rustbound Magic: present when the mod is, absent as a whole when it is not. Installs
without Industrial Story keep the four chapters that describe the Almanac's own ground.

---

**Only a ferment can spoil now.** The Almanac adds a risk to fermentation that vanilla does
not have, and until now it decided what counted as fermentation by exclusion: tanning, dye
baths and reagent prep stepped aside, and every other sealed barrel was treated as brewing.
On a modded world that net caught things no brewer would claim. Washing wool, rinsing offal,
composting, aging planks, and a long tail of other sealed work all carried a ferment's chance
of coming out as rot, steepest for the untrained, and composting could fail INTO the thing it
is made from. The decision now runs the other way: a sealed recipe must be recognised as a
real ferment, a cider, a wine, a pickle, a cheese and their kin, to carry ferment stakes at
all. Everything else completes the way its own mod intended, every time. Dyeing got the same
correction from the other side: a tannin or mordant bath on twine or cloth now counts as the
dye work it is, instead of rolling a brewer's dice because its colorant was not named "dye".

**Spelt is a grain, not a pelt.** A word-boundary slip had spelt cider and spelt wines paying
the tanner's trade instead of the brewer's since the classifier was written. Brewers of spelt,
your ledger works now.

---

**The ferment now asks for you, instead of failing in the dark.** Since the trades first
shipped, a low-rank seal carried a hidden roll: the barrel worked for days or a season and
could open as rot, with nothing to see coming and nothing to do about it. That roll is gone.
In its place, a ferment can begin to TURN partway through the seal. The cask says so when you
look at it, plainly, at any rank, and your answer is a real one: a beverage wants its film
skimmed off with a bare hand, a preserve wants a hand of salt pressed in. Tend it in time and
the batch is saved whole. Ignore it while you are there to hear it, and what comes out is rot,
honestly earned. Time away costs nothing: the window only runs while the sealer is on the
server, and a ferment that finishes still wanting a tend simply stands and waits, sealed,
until someone sees to it. Nobody loses a season's barrel to an evening offline.

How much a cask asks of you is the skill. Small batches ferment clean at every rank; the
bigger the batch and the greener the hand, the more times the dark will call you back, and
the narrower the moment to answer. A full barrel asks three visits of a novice and one of a
journeyman, and from Master I it asks nothing at all: seal it and walk away. Every cask draws
its own moments, so no two ferments knock at the same hour, and a trained eye can read a
quiet cask and be told when it will next want a hand. Any hand may answer, not only the one
that sealed: fermenting together is allowed to mean something.

---

**Mastery takes the time it was always meant to take.** The ladders for every trade have been
doubled, cooking's along with them. The old numbers were written as though a day's practice
came once a day; in fact the Almanac settles its accounts on the world's own calendar, and a
world runs through a day every forty-eight minutes. An evening at the anvil was quietly banking
four days of work, and the iron age was arriving in an afternoon. It now stands where it was
always described: Journeyman is weeks of real work, Grandmaster is a season given to one trade
and not the others. A world running a slower calendar stretches the same numbers further
without changing a setting.

Server keepers: `TierTotals` is not part of the config merge, so a world that has already
booted keeps the ladder in its own `ModConfig/almanactcm` files. The new numbers reach new
worlds only; an existing one needs them written in by hand, and doing so revalues every rank
already earned, which makes it a job for a wipe rather than a patch.

---

**The Almanac no longer refuses to load because of somebody else's mod.** Until now this mod
hard-required Smithing Plus. A hard requirement does not degrade, it refuses: Vintage Story
resolves it before any mod code runs, so on a world without that exact mod id The Almanac never
loaded, nothing ran, and no ledger was ever written. Players saw a mod that did nothing rather
than an error, which is the worst way for a thing to fail. It reached anyone running **Smithing++**,
the maintained continuation, because a fork keeps the code and changes the id. The requirement is
gone. The Almanac now works with Smithing Plus, with Smithing++, or with neither, and every
integration wakes or sleeps on its own. Going forward this mod will only ever require other
Almanac mods.

**Smithing++ is supported properly, not by accident.** All four integrations, bit-recovery
scaling, the reforge strip, forge heating for bits and native nuggets, and the cast-tool anvil
memo, test for either mod id and were verified member by member against both builds. One of them
now steps aside entirely: the anvil-look freeze fix, reported upstream in August, has been adopted
into Smithing++, which indexes grid recipes itself. Rather than shadow a working index with a
duplicate, The Almanac detects the fix and stands down. The same applies if Smithing Plus adopts it.

**One bad seam can no longer take the whole mod with it.** The Almanac applies eighty-odd patches
at startup, and a single one failing to resolve used to abort the load: no ledger, no save folder,
not one trade working, and a single line in the server log as the only evidence. Each patch is now
isolated. A seam that cannot bind reports itself, that feature goes quiet, and everything else
loads. The log says plainly whether the mod is running whole or running with gaps.

**Fermentaria's clay fermenter joins the Almanac properly.** The seal grant for the pre-metal
fermenter had never actually worked: it was wired to a class name that did not exist, and the only
sign was a startup line claiming Fermentaria was absent while it sat plainly installed. It is
wired now, and the Turn came with it, so a clay fermenter calls you back and can be tended exactly
as a barrel is. Its thirty litres against a barrel's fifty are accounted for, so the same batch is
a larger share of the smaller vessel and asks more of you.

**The apprentice brewer answers as often as the novice, with longer to do it.** Half a barrel used
to ferment unattended from Apprentice I. It is a quarter now, the same as Novice, and what the rung
buys is time: eighteen in-game hours to answer a turn against the novice's twelve. The fraction
holds; the leisure grows.

**Ranged and pottery numbers come into line with play.** An untrained archer's steadiness is
**0.80** of a common hand's rather than half, and clayforming and firing pay practice at the rates
the trades have actually been running at. The ranged page no longer calls the penalty "halved",
because a page should not hard-code a number that a server keeper can tune.

**Pages caught up with their code.** The Brewing pages describe the Turn instead of the dice roll
it replaced. Temporal Stability gained the two workings The Marginalia: Conjunction enables, the
Anchorhold tether and wayfaring, and its Grandmaster resist is now marked as needing that mod.
Hunting's trap lines are marked as needing Primitive Survival, which is the only thing that
provides traps: without it an untrained player was reading a penalty that could never bite and a
Grandmaster one that could never fire.


**Tailoring pays for tailoring.** The trade's whole vanilla chain was unpaid. Flax fibres become
twine, twine becomes linen, linen becomes cloth and cloth becomes a garment, and every one of
those is a grid recipe, while all three of Tailoring's station verbs sat behind the Spinning Wheel
mod. A player without that mod earned Tailoring from nothing but mending and dye baths. Worse, on
every install alike, **making a garment paid nothing at all**: the Almanac would stamp your
Tailor's Mark on a piece and credit you as its maker while granting you no practice for having
made it. Every step now pays. Spinning by hand pays spinning, weaving by hand pays weaving, and a
finished garment pays sewing, the same verbs at the same rate as the stations, which keep their
advantage where they always had it, in thrift of fibre rather than in practice.

**And a batch counts as a batch.** Nobody spins one twine at a time: you tip the harvest into the
grid and take the lot in a single pull. Every craft in that pull is counted, so a full basket is
paid as a full basket. The work still answers to the same curve it always did, where the fiftieth
twine of a day is worth a fraction of the first, and to the plainest limit of all, which is how
much flax you grew.

**The same correction reaches the apothecary's bench and the toolmaker's.** Every grant in the
Almanac was audited for this once it was found in the cloth chain. Two others counted a batch as
a single act: a tray of poultices or salves taken in one pull paid for one of them, and so did a
set of tool heads. Both now pay for the work that was done. Nothing else in the mod was affected;
the rest of the trades are paced by acts that cannot be batched in the first place.

**A garment pays for what it took.** Sewing now scales with the material actually consumed, from
half credit on the slightest piece to double on the heaviest, so a gambeson out of eight pieces is
worth more than a cuff out of two. Tools handed back to you, the sewing kit among them, are not
counted as cloth spent. A mend consumes only its patch and is paid accordingly, which is why
making and mending can share one verb without either flattering the other.

**And a tailor at a wheel and a loom can now fill a day.** The breadth requirement was three
techniques, which meant the natural two-station loop could never bank more than two thirds of a
day's practice however long it was worked. It is two now. Together with the chain above, a
Tailoring day costs about 117 practices where it used to cost 198, which puts the trade beside
Metalworking and Cooking rather than out past Fishing.


## 0.5.10 (2026-09-12)

One change, to one domain.

**Temporal Attunement learns at the edge of itself.** TEM practice now scales with how
frayed the practitioner is when the work happens. A whole meter earns exactly what it
earned yesterday. An empty one earns double. Every state between sits on a straight line
between those two, read at the moment the practice lands, from the same temporal
stability the game already tracks.

The reasoning is the domain's own: TEM is the study of the meter, and standing steady
behind a wall teaches less about instability than carrying some. The scout who limps home
drained banks more from the journey than the one who never left the calm, and a scholar
who thins themselves on purpose before a working session is making a real trade, spending
the safety margin the meter represents to learn faster from the state they entered.

This reads the game's own stability value, nothing else, so it behaves sensibly on any
world. Where The Quire's frontier mods are present, everything that moves the meter moves
this with it, and none of it is required. Server keepers can tune or flatten the effect
with the `temFrayXpBonus` entry in TEM's Bonus config; the shipped default is 1.0, which
is the doubling described above, and 0 turns the whole thing off.

---

## 0.5.9 (2026-09-11)

A hotfix for one silent way a player could stop banking practice forever.

**Practice that never came to rest.** A day's work settles at a boundary the Almanac keeps
per player, one mark naming the last day it brought in. If that mark ever came to sit ahead
of the world's own calendar, the day never arrived. Every technique kept reading "settling
at rest", every ladder stayed where it was, and nothing anywhere said why. It could not be
waited out either, because the calendar had to climb back to a day it had already been told
was finished.

The mark gets ahead when the world moves and the Almanac's file does not. That file lives
beside the saves rather than inside them, so a world restored from a backup, a world
regenerated under a name it has used before, a save folder carried in from somewhere else,
or a clock wound backwards by hand all leave it stranded in a future the world will not
reach for days. No world can honestly be in that state. The Almanac stops trusting the mark
when it finds one, pulls it back to today, says so plainly in the server log, and the next
day's rest brings the work in.

**Deaths that cost nothing.** The same stranding hit the mark remembering your last costly
death. Sitting in the future, it held the grace window open for good, so dying scattered
nothing at all. It is cleared on the same terms. Death costs what it should again.

**`/tcm nextday` can name a player.** The admin who can run it is rarely the player who
needs it. It now takes an optional name, so a stranded ledger can be brought in from outside
instead of only by its owner, and it runs from the console when a name is given.

Anyone already stranded is repaired by updating. The mark is corrected the first time the
engine looks at it, and the practice piled up behind it comes in at the next rest. Nothing
accrued is discarded.

---

## 0.5.8 (2026-09-10)

Cooking pays for cooking now, and stops paying quite so well for eating.

**A pie is worth building.** Assembling one takes six separate acts, a dough base, four
fillings and a top crust, and every one of them used to bank nothing at all. Only the oven
was ever watching. Closing a pie with its crust now counts as work in its own right, once
per pie, which is the one moment in the build that cannot be repeated by clicking at a
half-finished one.

**And a pie is worth baking.** A pie takes the whole oven, so it came out worth a quarter
of what four loaves were worth out of the same oven, the same fuel and the same wait, while
costing four dough and eight fillings to make. Anything that fills an oven on its own now
pays double for it. Not quadruple: a pie is one dish and four loaves are four.

**The saucepan finally counts.** Simmering has been quietly signing your name to its results
for months without ever crediting the work. It grants practice now, which puts the pan
alongside the pot and the oven where it always belonged.

**Charring meat on a stick pays less.** It is the one thing every seraph does daily without
owning a station, buying an ingredient or preparing anything, and it had drifted up to
paying nearly as well as real kitchen work. It comes back down. Nothing else on the table
was cut, because the daily ceiling was already doing that job: an honest cook was never
near it, and shaving every number would only have meant more clicking for the same day.

**Cooking climbs slower than the other trades.** Every rung of the Cooking ladder is a
quarter longer than its neighbours in other domains. This is the only domain nobody opts
out of, because everybody eats, and the honest place to price that is the ladder rather than
the numbers over your hotbar. A cook's day still reads like a cook's day. It simply asks for
more of them.

Servers that have tuned any of these values keep their own. Servers that have not will pick
the new ones up on the next start, with one exception: the ladder itself is not part of that
merge, so an existing server wanting the slower Cooking climb has to change TierTotals in
ModConfig/almanactcm/COO.json by hand.

The oven paid for work nobody did, three ways, all of them out of one mistake: the
check that decided whether something taken out of an oven was a finished bake read the
item's name instead of its baking chain.

Firewood was the worst of it. An oven's fuel sits in the same inventory its loaves do,
and the game hands the fuel back first, so an unlit oven would let you drop a log in,
take it straight back out, and collect a full baking credit for it. Every two seconds,
for as long as you cared to keep clicking. An unbaked pie taken back out paid the same
way, and so did a raw doughball from Expanded Foods, whose name does not begin with the
word the check was watching for.

None of that pays now, and the reason it does not is better than a longer list of names
to refuse: the oven reads where a thing sits on its own baking chain. Raw and part-baked
are unfinished, charred is the ruin, and what is left is the good. That holds for any
mod's chain as readily as for vanilla's, including the ones that end at the good because
they cannot burn at all, like roasted peanuts and dried seaweed.

The same reading now decides whose name goes on a dish, so a raw doughball no longer
leaves the oven signed as somebody's finished loaf.

Planting a tree seed pays when a sapling appears, and not before. Shift-clicking a walnut
seed at cobblestone banked planting practice and handed the seed straight back, so the one
forestry verb meant to be limited by how many seeds you had turned out to have no limit at
all: one seed, any stone wall, as long as you cared to keep clicking. The refusal never
reached us, because the game raises that failure on your own screen and tells the server
nothing about it. So it asks the ground now rather than the click, and a seed that finds no
purchase teaches nothing. The same change quietly fixes a second thing nobody had hit yet:
credit used to watch the crouch key while the game plants on the shift key, which are the
same key until you rebind one of them.

Butchering an animal you raised no longer throws you off the server. Reaching for the
carcass of anything that carried a raiser's mark raised a server-side error and
disconnected whoever reached for it, which walled off the end of the husbandry road:
raise the goat, go to butcher it, get thrown out. Wild kills were never affected, so
the fault found only the players who had done the longer work.

The cause was ours. The carcass credit check reads your inventories to see what the
butchering hands you, and the inventory list every player carries includes the creative
palette, survival characters included. On a server that palette has no open tab, so
counting it fails. It never holds a butchering drop, so it is skipped now, the way it
should have been from the start.

**The Stockman's Eye.** A wild-caught ewe refuses the pail nineteen times in twenty, and
one born three generations into your care never refuses at all. The game has always run
on that and has never quite said so, which leaves a new hand kneeling at an animal that
will not give, reading it as a broken pail rather than a wild herd. A stockman reads the
animal instead. Look at a milkable beast and she tells you how she is likely to take being
handled, and further along, how many births stand between this line and one that holds
still. Nothing about the milking itself has changed. She is exactly as willing as she ever
was; you are simply no longer guessing why.

Two things the game never told anyone are now said out loud, because both change what you
do next. A refusal takes nothing from the day's milk, so there is no cost to trying again
beyond her temper. And a beast that refuses does not always turn on you, which is a
difference worth knowing before you kneel down: what she will do is read from what she is,
not from what her species is called.

The reading is a farmer's, so it comes with the rank. Untrained sees the lactating window
and nothing else. A Novice reads the animal. An Apprentice reads the line.

---

## 0.5.7 (2026-09-07)

Untrained fishing loosens its grip a little. The escape chance before your first
FIS rank drops from 25% to 20%. The one that got away still takes your bait with
it, and the chat line has always said so; check your hook after a fish turns
away, because an empty hook gets inspected and refused until you bait it again.
Live testing on a full pond showed the old rate reading as "fish never bite" to
new anglers, which is a harsher lesson than the pond meant to teach.

Native metal comes back to the forge. Metal bits and native copper, gold, silver and
platinum nuggets can be warmed in a forge again, the way they could before Smithing Plus
took over bit-working from Toolsmith and the forge half of the handoff got dropped. The
math is honest: a heated piece is worth exactly what it smelts to, slag voxel included.
A heated nugget is raw material, so it feeds an in-progress piece on the anvil and never
asks what you want to make; bits remain smith's stock with every verb Smithing Plus
gives them. Ore nuggets still belong to the crucible.

---

## 0.5.6 (2026-09-06)

The forecast itself is now earned. The bells and the written storm sense already
arrive at your rank's own lead, but the raw schedule still rode the wire to every
client at join, and any clock HUD would read it out days early. The server now keeps
that page closed until your own window opens.

- **Storm-blind means the HUD too.** The synced storm schedule carries a far-future
  placeholder until the next storm crosses YOUR Storm-Sense lead, then the truth
  arrives in the same breath as the bells. Clock and HUD mods (HudClock, Status HUD's
  tempstorm element) light up at exactly the earned second and not one sooner.
  Untrained sees nothing at all until the sky breaks.
- **Nothing vanilla changes.** Storm visuals, the waning bell, and Temporal Symphony's
  fog and bass all key off the active-storm fields, which stay truthful everywhere.
  Verified against TS 2.3.2's client: it never reads the schedule.
- **One switch.** The gate rides the same StormShiftTEM flag as the warning shift.
  Off means stock behavior everywhere, and toggling off live restores the true
  schedule to everyone online.
- **A test lever.** `/tcm stormin <realminutes>` (admin) parks the next storm exactly
  that many real minutes out, so the whole reveal ladder can be watched end to end.
  Every warning system re-arms on the new schedule by construction.
- **Arcana follows Rustbound Magic 4.0.** The big RBM rewrite moved two of the seams
  Arcana hooks into. The spell base class changed namespaces, and the ritual XP funnel
  split in two: rituals in one place, the oculus in another. Casting practice, school
  familiarity, the over-tier backfire, and laboratory credit for rituals and the
  oculus all ride the new locations now. The old locations still resolve too, so the
  same build runs on 3.2.5 or 4.0.4. Everything else survived the rewrite untouched,
  verified against the 4.0.4 decompile. The mana re-root never depended on those seams
  in the first place.
- **The new rite and the new portal both count.** RBM 4.0's Ritual of Binding pays
  laboratory practice like every other completed working, on its own tunable knob.
  The redesigned Thaumic Foundry credits whoever feeds its portal, not merely whoever
  last touched the core. Run the station through the portal alone and its products
  are still yours.
- **Your treant is not quarry.** RBM's pets live in the same mod domain as its
  monsters, so the Duelist's and Marksman's Eyes would read a mage's own follower as
  a target. Animus companions and familiars are now excluded from both.

## 0.5.5 (2026-09-03)

Marked food behaves like food again. A grower's mark is a signature, not a different
vegetable, and the game now agrees everywhere it used to argue.

- **Marked produce cooks.** An onion carrying a Cultivator's Mark counted as no
  ingredient at all in the pot; a whole harvest of marked vegetables could not make a
  soup. Marked and plain now read as the same good at every one of vanilla's identity
  checks: the cooking pot, the firepit, the trough, crates and shelves, and plain
  inventory stacking.
- **Marked and plain stack, by the quern's own law.** Merging two stacks of the same
  hand keeps the mark. Merging mixed hands, or marked into plain, comes out plain,
  exactly as a mixed batch already behaved at the quern: the mark tells the truth or
  it comes off. No merge can talk a stack UP to a better mark, so the spoilage value
  of a Grandmaster's produce cannot be laundered onto anyone else's.
- **Fiber and straw stop carrying names.** The harvest stamp now rides only what the
  mark is FOR: food that keeps and seed that breeds. Flax fiber with a farmer's name
  on it was a stacking headache with nothing underneath.
- **Heirloom seeds still refuse to mix with plain seed.** That one is a strain, not a
  signature, and keeping the stacks apart is what protects the line from one careless
  shift-click.

Nothing to migrate: food already marked in the world cooks and stacks the moment the
server updates, and stray fiber marks dissolve on their first merge.

## 0.5.4 (2026-09-02)

The Temporal calling reaches across the aisle. Both changes ride one bridge that only
wakes when The Marginalia: Conjunction is installed; the two mods still reference
nothing of each other, and a TCM without Conjunction behaves exactly as before, to the
byte.

- **Your training carries the tether.** Where Conjunction's Anchorholds stand, the calm
  around a consecrated pool now reaches as far as YOUR Temporal rank says it does:
  900 blocks untrained, climbing the seventeen earned steps to 24,000 at Grandmaster.
  Before the bridge every player stood at the untrained wall no matter their rank; a
  storm-warden's title was worth nothing to the ground under their feet. The ladder
  itself lives in Conjunction beside the ring table it feeds, so tether balance is
  tuned there; TCM's half of the bargain is only the level. On the wire it is a single
  provider handed across by reflection, warned and skipped if either side is missing,
  and unhooked clean on world exit.
- **Wayfaring.** A new Temporal technique for the walk that comes back. Cross your
  wall, range the frontier, and return home alive: the crossing back banks practice
  scaled by how far and how deep the excursion ran, every block walked out there
  counting more the deeper the ring it was walked in. Only the living collect. Dying
  voids the run (the tether debt has already priced that death once), logging out in
  the frontier voids it, creative flight earns nothing, and a doorstep dip across the
  wall is not an expedition. A serious mid-ring circuit banks about what two rust-mob
  kills would; no single homecoming, however suicidal, mints more than about six.

## 0.5.3 (2026-08-30)

- **A felled tree leaves a stump.** Strike the base and the trunk goes over the way it always
  has, but the butt stays in the ground as a new block: bark on its sides, rings on its cut,
  roots lifting the dirt around it, one for each of eleven vanilla species. It is the hardest
  wood the tree had (the log's own hardness and a quarter again; ebony's is the toughest block
  in the family) and one more chop clears it, paying two or three firewood and never a clean
  board. Cut low enough to walk over, so a cleared forest is not an ankle-catcher field. A
  strike partway up the trunk fells from the strike point and leaves no stump; the logs below
  stay standing, as they always have. Trees the Almanac has no stump for, redwoods and every
  modded species among them, keep their bottom course standing as plain trunk instead: same
  wood, same chop, only the shape differs. Works with FallingTree and without it; the felling
  credit is untouched, and a stump can never be swept into the next tree's fall.
- **Wood remembers what it is** (staged; brief: idg-divorce). Every log carries a hardness
  drawn from real Janka figures on a logarithmic curve: kapok at 0.70x vanilla, pine exactly
  vanilla, ebony at the 1.80x ceiling, identical on barked, debarked and resin logs, with
  every modded species held at vanilla. Independently derived from public data
  (resistance = 4.5 x clamp(1.0 + 0.46 ln(J/540), 0.70, 1.80)); nothing copied. The patch is
  gated INVERT on In Dappled Groves and stays inert until that mod leaves the pack, then arms
  itself on the next boot with no coordination.

## 0.5.2 (2026-08-30)

Two farming answers out of the first beta week.

- **Only ground you tilled teaches.** Familiarity was meant to be earned by growing, and the
  book already said so; three harvest seams didn't. A wild crop pulled off unworked ground
  banked the same learning mark as a farmed one, so a walk through the weeds could carry a
  plant to Versed without a seed ever going in the ground. All three seams now gate on
  farmland under the harvest: the row-crop break, the cut-and-come-again pick, and the vine
  fruit, which never stands on farmland itself and instead looks for its motherplant on
  farmland beside it. Wild pulls still pay Foraging practice as the real work they are; what
  they no longer pay is knowledge. This is the rule the orchard seam has held since 0.5.0,
  applied to the rest of the field.
- **The fallow mat now explains itself.** Involved Farming stands a Fallow block on every
  harvested square and puts the how-to in the handbook, where nobody reads it mid-harvest.
  Testers were breaking the mat by hand and quietly eating that mod's 5% nutrient spill
  without knowing there was a choice. The block's hover now carries the two lines that
  matter: the soil under a standing mat mends toward a tenth more than worked land holds, and
  the hoe re-till is the clean removal while the hand-tear spills 5% of every nutrient. The
  Turned Earth's rest chapter says the same in full. Invfarming-conditional; without that mod
  nothing changes.

## 0.5.1 (hotfix, 2026-08-28)

Two 0.5.0 features never ran on the server. Both were found by reading the boot log after the
deploy rather than in testing, which is the argument for reading it every time.

- **The tool remembers every hand that made it, and now it actually does.** The part-quality
  levers bound to a parameter by NAME, and the name was wrong by one capital letter: the game
  spells it `allInputSlots` on the type we hook, and `allInputslots` on several of its own
  overrides. The patch threw at load, so no haft or binding ever carried its maker's quality.
  All three seams now bind by position instead of by name, which no rename can break.

- **One bad seam no longer takes the good ones with it.** The three part-quality seams ran
  inside a single unguarded block, so the binding seam's failure also stopped the assembly seam
  that APPLIES the quality from ever patching. The handle seam survived only because it happened
  to run first, which meant the feature was stamping a mark that nothing would ever read. Each
  seam is now tried on its own and reports its own failure.

- **The storm warning reaches Temporal Symphony users again.** Sending one of Temporal Symphony's
  own packets looked up `SendPacket` by name alone. There are two overloads, so the lookup threw
  every time and the per-rank warning quietly fell back to plain chat. The overload is now chosen
  by its shape.

---

## 0.5.0 (in development)

The gap pass: every domain reviewed and the weak ones lifted toward the bar Metalworking
sets. Groundwork first: the pre-ascension fix list from the 2026-08-17 domain verb review,
because Grandmaster work builds directly on this state.

- The farmer learns each crop by name. Knowledge of a crop is now earned by harvesting it,
  not granted for existing, and what you know of one crop spreads partway through its
  family, never all the way. Vanilla used to show farmland moisture, nutrient figures, and
  every crop's demands to anyone who looked. Now an untrained eye reads nothing in the
  soil; a Novice reads it in rough words; an Apprentice reads bare ground in full figures,
  but a planted crop stays a stranger until you have grown it, or its kin, enough times to
  know it; and from Journeyman, once a family is truly known, the ground itself remembers
  for you what it last bore. Rank decides what your hands do; familiarity decides what you
  know. They never cross.

  **What changed, on the plant side.** A crop reaches Acquainted at **2** credited harvests
  and Versed at **8**. A family opens its shared reading when its members' own counters sum
  to **16**. What you know of one crop carries **half way** into its kin, and kin alone stop
  you **one short of Versed**, so the last step to knowing a crop is always your own hands.
  Four of the thirteen families have a single member and so have no kin term at all. The
  taxonomy is 13 families over 46 crops, and the Breeding Addon's size varietals fold onto
  the species, so a gigantic carrot teaches carrot. Server knobs, all in
  `ModConfig/almanactcm/`: `FamAcquaintedHarvests`, `FamVersedHarvests`,
  `FamFamilyVersedSum`, `FamSpread`, `FamKinCeiling`, `FamCountCap`.

  **Two limits worth knowing before you plan around it.** A crop teaches **once per in-game
  day** no matter how much of it you lift, so a single large field and a long patient season
  teach the same amount (`FamMaxCreditsPerDay`). And a harvest only teaches if the plant was
  at least **half grown**; ripping seedlings teaches nothing (`harvestRipeFloor`, 0.50).

  **What changed, on the ground side.** Below Novice I the soil tooltip is cleared outright.
  Novice reads words rather than numbers: parched, damp or soaked for moisture, poor, fair
  or rich for the dominant nutrient. Apprentice I and above reads N, P, K and moisture as
  figures. That ladder is rank alone and never consults familiarity, exactly as the plant
  side never consults rank.

  The full ladder, and what it comes to across a growing year:
  [familiarity](https://thequirevs.com/farming-0-5.html#familiarity) and
  [the two channels](https://thequirevs.com/farming-0-5.html#two-channels)

- The crop tells you when it is worth taking. Some crops do not ripen and hold the way
  vanilla crops do: they bear most partway up the ladder, then fall away into a last stage
  that gives seed and rot and no food at all. Vanilla's readout calls that last stage ripe,
  which aims a farmer at the one moment that feeds nobody. A grower who knows such a crop
  now reads it properly. "Ready" means ready for the table, never for the seed head. Two
  stages past its best the plant is going over, and every day it holds after that costs
  you. At the end it has gone to seed and says so plainly.

  **What changed.** The reading is built per species by walking the block registry's own
  drop tables, stage by stage, and caching the result, so it stays true when a pack retunes
  a crop and needs no list kept inside the mod. Nine chaff codes (rot, grass, hay, thatch,
  straw, firewood and kin) are struck out before the food total is counted, so litter never
  reads as a harvest. "Ready" is the first stage carrying the maximum food. "Going over"
  fires two stages past that, which is the second stage of decline rather than the first.
  Size varietals keep their own ladder, because a gigantic carrot is not a normal one.

  **This only fires for crops that turn over**, meaning ones that either bolt to seed or
  change what they yield near the end. No vanilla crop does either, so on a vanilla install
  every crop takes the ordinary young / grown / ready reading and nothing here is visible.
  Art of Growing supplied the turning crops this was written against and was retired from
  The Quire on licence grounds, and De Artibus Rusticis, the other source of them, is not
  in the pack either. The reading is correct, general, and currently waiting for a roster
  that exercises it.

- The seed fork is built, and nothing on the current roster triggers it. Where a crop makes
  taking the product cost the propagation, so that a harvest taken for the table returns no
  seed at all and only the bolted plant gives any, a grower who knows the crop is told the
  price before paying it, and one who knows it well is told the whole fork: which stage
  bears best, roughly how much, and what running it on instead would trade away.

  **Said plainly because it would otherwise read as a promise.** The warning is gated on a
  crop that both bolts and never gives food and seed from the same stage. No crop on the
  live roster satisfies the second half, so no player will see either line today. This is
  groundwork for the successor to the retired Arts chain, which is where that trade-off was
  going to live. It is recorded here so it is not rediscovered as a bug later, and so
  nobody goes looking in game for a message the code cannot currently produce.

- The legumes give back. Seven pulses now return nitrogen to the farmland they stand in,
  each to its own measure and never past its own ceiling. Crop rotation stops being lore
  and starts being practice.

  **What changed.** Nitrogen added per growth stage, and the ceiling it climbs toward:
  alfalfa 2.5 to a cap of 90, fava beans 2.0 to 85, lentils 1.2 to 70, peas, peanut and
  licorice 1.0 to 70, soybean 0.4 to 55. Nitrogen only; phosphorus and potash are never
  touched. The cap is hard rather than soft, so at or above it the plant adds nothing at
  all. Fixation rides a completed growth step, which means a plant left standing ripe banks
  no more than one that was taken on time.

  **What is live depends on your modlist.** Soybean, peanut and licorice patch vanilla
  crops and work anywhere. Fava beans, lentils and peas need De Artibus Rusticis; alfalfa
  needs Biodiversity: Crops. Without those, four of the seven are inert, and The Quire runs
  neither, so three legumes fix nitrogen on this server.

  Why the rotation pays: [the reason to rotate](https://thequirevs.com/farming-0-5.html#rotation)

- Some crops are picked, not pulled. Seven crops can now be harvested by hand at their
  bearing stage: the plant gives a small pick and falls back to regrow on the farmland's
  own clock. Breaking the plant remains the full and final harvest. Keep picking small, or
  pull the plant; that is the standing trade.

  **What changed.** The bearing stage, the stage it falls back to, and what one pick gives:
  chives 6 back to 4 (about 1.5 herb), leaf lettuce 6 back to 4 (about 1.5), eruca 5 back
  to 3 (about 2), estragon 6 back to 4 (about 2), cucumber 12 back to 9 (about 2, the
  longest ladder of the set), tomato 7 back to 5 (about 3, the largest pick), alfalfa 8
  back to 5 (about 1.5). The pick takes six tenths of a second and never breaks the block,
  which is why breaking still pays the whole plant. Regrowth uses the farmland's existing
  timer, so no second clock is introduced. Horseradish was deliberately left out: a
  perennial root is dug, not picked.

  **None of the seven is a vanilla crop.** Five need De Artibus Rusticis and two, tomato
  and alfalfa, need Biodiversity: Crops. In an install with neither, this entry does
  nothing, and that includes The Quire as it stands.

- Yield answers to the crop, not to a single curve. A per-crop, per-rank yield table now
  sits in server config, generated at the old behaviour on first run so nothing changes
  until somebody deliberately tunes it.

  **What changed.** `ModConfig/almanactcm/FAR-yields.json` is written on first world load
  with one row per crop, 46 of them across 13 botanical families, and six bands per row:
  `untrained`, `novice`, `apprentice`, `journeyman`, `master`, `grandmaster`. Generated
  values are the legacy shape, 0.85 untrained and 1.0 everywhere above, so a fresh install
  behaves exactly as 0.4.40 did. The bands map to levels 0, 1-4, 5-8, 9-12, 13-16 and 17.
  The table applies at both harvest seams, breaking the plant and the cut-and-come-again
  pick. A row set to zero or below is read as 1.0, so no crop can be zeroed through this
  file, and an unreadable file logs an error and is left untouched rather than overwritten.

  **Two corrections to how this was described.** The flat Untrained dock is not replaced;
  it survives as the fallback for any crop with no table row, and it lives in
  `ModConfig/almanactcm/FAR.json` as `harvestDockUntrained`, not in the yield table. And
  `enabled: false` lifts TCM's RANK hand off yield, dock included, but soil sickness
  applies its own multiplier before the table is consulted and is not covered by that
  switch. The honest claim is that the switch removes rank from yield, not that it removes
  TCM from yield.

- The kill ledger stops counting the barn. Hunting credit for a kill now applies the same
  livestock fence as combat: owned, tamed, domesticated, or an established captive lineage
  (generation 2 and up) is husbandry, not the hunt. Before this, only the ownership checks
  applied, so slaughtering bred stock banked wild-kill practice. The kill's repeat guard
  also moves from a once-per-second window to the same species-and-area shape combat uses,
  so pen slaughter collapses to a single credit instead of paying at exactly the cadence
  slaughter runs at. The per-species kill tally behind the Hunter's Map reads honestly now,
  which matters more than the practice: that tally is the record a Hunting ascension will
  one day be judged against.

- One fire no longer shields the rest of the line. When an overdriven wooden part ignited,
  the burning part was torn out of the running machinery mid-inspection, which quietly
  abandoned the rest of that tick's sweep: every other overheating part skipped its check
  and its discharge until the next half second, making ignitions self-throttling on a busy
  line. The sweep now takes its notes first and lights its fires after, so every part over
  the line gets its roll on every tick.

- The Glassmaker's Mark names the glassmaker. The maker stamp and the thermal window used
  to be written when a piece was LOADED into the annealer, by whoever held it: the mark
  could name the wrong hand, a Grandmaster could stamp a novice's work by doing the
  loading, and the ranked shatter window did not exist during the carry from the mold to
  the annealer, which is exactly when a cooling piece is in danger. The stamp now lands
  the moment a blown or cast piece reaches its maker's hands, survives the workbench's
  cold-working steps, and the annealer only stamps a piece that arrives with no mark at
  all, naming the holder, as it always did for pieces from before this change. A freehand
  piece annealed straight off the pipe still carries no mark; that gap is known and stays.

  **One behaviour worth stating outright.** Stamping does not brand only the piece you have
  finished. It brands every unmarked raw-glass stack anywhere in your inventory at that
  moment. That is deliberate rather than accidental, since unmarked glass is by definition
  glass nobody has claimed, but it does mean a stack picked up unmarked and carried becomes
  yours the next time you blow or cast. Creative inventories are skipped.

- A rank-up banner survives a disconnect. The ceremony held for a player inside login
  protection was queued in memory only, so logging out within a few seconds of an
  overnight consolidation discarded the banner permanently. The rank itself was always
  safe; the moment was not. Held ceremonies now ride the world save and greet the player
  on their next login, gated by the same grace and protection rules as a fresh one. This
  is groundwork as much as courtesy: the ceremony pipeline is what a Grandmaster
  ascension will one day extend, and it had to be durable first.

- A Lasting brand outlives a relog. A branded potion's extended duration was applied at
  the drink and forgotten: logging out and back mid-effect rebuilt the effect at its base
  duration and clamped the remaining time down to it, so the Grandmaster's headline
  emphasis quietly died on every reconnect. The brand's multiplier now rides the effect's
  own save record, written at the drink and read back at the restore, so the effect
  resumes with exactly the time it had left. Potency was never affected; only time was.

- A rust-mob kill wakes the temporal sense. Killing a drifter, shiver, bowtorn, bell or
  locust now banks Temporal practice at half the kill's worth, alongside the full credit
  to the weapon's own calling. The tier scaling rides along: a deep drifter teaches more
  than a surface one. This is the practice loop the temporal repair gate stands on.
- Butchering a raised animal pays the barn and the knife alike. Dressing a beast that a
  player raised (the trough's own attribution) now splits its practice evenly between
  Hunting's dressing and a new Farming butchery verb, same total as before. Wild game is
  untouched: no stamp, full Hunting credit, exactly as it was.

- The fighter's deeds go on record. A perfect parry, a ranged kill, and the long kill
  from past the Marksman's Eye's own reach, where no aiming aid can have helped the
  shot, now each write a silent tally to the fighter's own knowledge, the same book
  the Storm-Warden's deeds already keep. The tallies pay no practice and show nothing
  off; these are the ledgers a Melee or Marksmanship ascension will one day be judged
  against, and until now both callings detected the feats and forgot them in the same
  breath.

  **What counts as ranged is worth knowing.** A kill is filed as ranged when a separate
  projectile delivered the blow, not by what you were holding and not by how far away you
  stood. A thrown spear is a ranged kill; the same spear thrust is a melee one. A bow fired
  at two paces is still ranged. Distance only decides whether the long-kill tally is bumped
  as well, at sixty blocks, which is the Marksman's Eye's own outer reach.

  **Caught before release.** Adding these two counters silently reparsed the kill grant, so
  for a time every melee kill wrote to the ranged tally and a ranged kill paid both Melee
  and Marksmanship at full rate. It compiled without a warning. Fixed before this shipped;
  recorded here because the failure left no trace anywhere else.

- The drying rack pays whichever trade the drying served. Dried herbs off the alchemy
  rack pay Alchemy exactly as before. Food dried off the same rack, the meats and sausages
  hung there thanks to Expanded Foods among anything else edible, now pays Cooking's drying
  credit, the
  same one the meat hooks and drying frames pay, where before it passed every honesty
  check and paid no one at all. Same anti-farm gates, same once-per-rack-per-minute
  pace; nothing changed for herbs.

- The refined tackle asks for Apprentice hands. Ithania's fish trap and fish net now
  open at Apprentice I Fishing: below that, the trap refuses to be set (it stays in
  your hand) and the net refuses the swing. Everything around them stays free at any
  rank: baiting and emptying a trap someone else set, the worm bin and compost bin,
  the fillet knife, the logbook and tags. One player can set the line and another of any
  rank can run the collection rounds, the same division the temporal repair gate draws.
  There is one threshold and nothing above it changes how the tackle behaves. The
  primitive gear, basket, trotline, weir and spear, remains the road that gets you
  there, and all of it now wants bait: an unbaited basket or trotline catches nothing
  on this server, with the weir left as the one baitless exception, slow and patient
  by design.

- The brick oven asks for a Journeyman. The Stone Bake Oven, the settlement-scale
  bakehouse, now opens at Journeyman I Cooking: below that rank it refuses every
  interaction. No firewood goes in, no pan or cook pot lands on the top, no loaf
  enters the chamber, so no fuel is ever wasted on a bake its cook cannot finish.
  Everything beneath it stays free at any rank: the firepit, the clay pot, the clay
  oven, the quern, the mixing bowl, the whole stone and clay kitchen. Journeyman is
  the rank where work starts bearing your name, and the oven that feeds a village
  belongs to it.

- The potter earns the broader stroke. Clayforming's 2x2 mode now opens at Apprentice I
  Pottery and the 3x3 at Journeyman I, adding and removing alike; below the rung the
  click lands, nothing moves, and a word says why. The single-voxel stroke is never
  gated at any rank, because pottery's day-one reachability is the point of the
  calling. The duplicate-layer stroke is not gated but learned: where the game always
  copied a flat four voxels per click, an untrained hand now manages two, Novice I
  restores the four, and the count climbs through five to six by Master and holds. The
  powered pottery wheel is untouched: it remains the accessibility option at low rank and
  the mass-production path when driven, at double the hand rate. One correction to how
  that has been described elsewhere: the wheel places one voxel per use before its
  multiplier, not three.

- The tool remembers every hand that made it. A handle now carries the quality of the
  woodworker who made it, and a binding its own maker's, leather bindings by the
  hunter's hand, fibre and cloth by the tailor's, the same banded figures the smith's
  head has always carried: five percent more part durability from a Journeyman's
  work, ten from a Master's, fifteen from a Grandmaster's. The quality is stamped on
  the part when it is made and settles into the tool when it is assembled, through
  the tinkering system's own part durability, so nothing double counts. A plain
  stick was never made by anyone and stays plain, and work below Journeyman stays
  unmarked, because a mark always means something. One tool can now carry three names on
  its tooltip: the smith at the head, the woodworker at the haft, and the tailor at the
  binding. An earlier draft of this note claimed a fourth, the engineer who keeps it
  serviced; that line belongs to wear and tear on a block and never renders on a tool. The
  hunter's hand counts toward a leather binding's durability but the visible credit line
  reads Tailoring for every binding material.

- The brewer learns to read the dark. A sealed barrel has always been a black box; now
  your Brewing rank lights it up when you look at one. An Apprentice reads roughly how
  many days the seal still needs. A Journeyman reads what the batch is turning toward
  and the time to the day. A Master reads the count it should give when it opens.
  Below Apprentice the dark keeps its counsel, exactly as before; nothing vanilla
  showed was taken away, because vanilla showed nothing at all.

- The Brewmaster's measure: a Grandmaster's seal can pay over the rating. One sealed
  ferment in four from a Grandmaster's hands comes out a tenth over its rated count,
  never less than one portion extra, barrel and clay fermenter alike. It fires at the
  top rather than climbing to it, the same shape as the Cook's Mark, and it lives
  entirely in the count, so no liquid ever carries an attribute the barrel could
  erase. It reaches anything that finishes in a barrel or a clay fermenter, which means
  preserves and brews. Distilled spirits do not qualify: distillation banks its practice at
  the boiler and has no completion hook for the measure to fire on. The measure is the first
  thing the calling gives its Grandmaster beyond the words on the label.

- No remedy without a maker outdoes the best maker's work. An unbranded healing item,
  loot, trader stock, anything that never knew an alchemist's hands, used to wake a
  downed player at FULL health, straight past the hard 80 percent ceiling a
  Grandmaster's own work respects. It now wakes them at the unbranded floor, roughly a
  fifth of their health, exactly as the remedy ladder always claimed. Whose remedy you
  carry matters most at the moment it matters most.

- The herb rack remembers its alchemist, not its last visitor. Taking dried herbs off a
  rack used to re-mark the rack with the taker's own rank, so a Master's preserving
  touch vanished the moment anyone else collected from it. Placing marks the rack now;
  taking never does. The mark follows whoever loaded the rack, with no filter on what was
  loaded, so anything the rack accepts will set it.

- An annealer batch banks once, as its own book always said. Retrieving a finished batch
  across several seconds used to pay the annealing credit again for each second the
  unloading took; now loading the annealer arms a single credit and the first finished
  piece taken collects it. The rate a batch pays is unchanged; what changed is the number
  of times it pays.

- Building the machine teaches the builder; running it teaches no one. The mill was ruled
  to grant nothing for use, and this is the other half of that ruling: the first time a
  machine you built genuinely runs, power delivered to it or its first output turned, the
  builder banks a large one-time Engineering credit. Every machine type pays its own
  first: the first windmill, waterwheel, helve hammer, pulverizer, mechanized quern,
  chopper and sawmill, and with IndustrialStory the first reverberatory furnace that
  takes heat with its structure whole. Repeats of a type pay half of the one before until
  the fourth, then hold at a floor rather than halving forever: the sequence runs 20, 10,
  5, 2.5, then 2 from the fifth build onward. A decorative or misassembled machine pays
  nothing at
  all: the credit waits until the thing runs, however long that takes, and it waits for
  its builder, not for whoever stands near. A hand-cranked quern never counts; the same
  quern first turned by an axle does.

- Rigging an automated station takes the trade. The Immersive Woodworking chopper and
  sawmill now ask Apprentice I in Engineering to assemble: below it, an incomplete
  station refuses the part and the part stays in your hand. A complete station is
  another matter entirely: swapping a worn head is maintenance and passes at any rank,
  and feeding logs or taking lumber was never gated and still is not.

- Trapping pays for the first time, and the trap answers to its setter's hands. The catch
  in a snare or deadfall was never an item sitting in the trap: it is the animal dying
  beside it, and nothing ever credited that, so the trapping ledger has been empty since
  the day it opened. Now a trap kill banks trapping practice for the trap's owner. The
  owner's rank works the trap itself: a green hand's set loses its bait and springs empty
  more often than the stock numbers, a ranked hand's set fails less often, and no rank ever
  makes a trap certain. At the top, one kill in four leaves the trap still set with its
  bait untouched, the line still working. Unowned traps, and traps whose owner is offline,
  behave exactly as stock and bank nothing.

  **The figures, because an earlier draft said "about half" and that was too generous.**
  Stock failure is 19 percent. A Master's set fails about 13.5 percent of the time and a
  Grandmaster's about 11.6, so the best hands cut failure by roughly a third. The knob
  underneath reads as a larger reduction than the rounding ever delivers.

- The raised split follows the carcass to the workstation. Butchering a player-raised
  beast at the hook or the table now pays the barn and the knife alike, half to Hunting's
  dressing and half to Farming's butchery, on the same seam the field knife has used since
  it landed.

  **It is an even split of the act, not of the reward.** The two verbs are not worth the
  same per unit, so half of each is not half of the total: Farming's butchery pays twice
  what Hunting's dressing does, and a raised carcass taken at the station banks half again
  what a wild one does. Both an earlier draft of this note and a comment in the code called
  it "same total", which is true of the field knife, where the two verbs match, and false
  at the station. Raising a beast is meant to be worth more than finding one. The
  arithmetic was simply not what either description claimed.
  Before this the attribution died twice on the way to the station: the carcass pickup
  copied the animal's weight, generation and drop table onto the item but not who
  raised it, and the skinning stage rebuilt the item keeping only the mod's own three
  attributes. The stamp now survives the pickup and every stage of the work. Wild game
  at the station pays full Hunting exactly as before.

- Mending temporal machinery takes the trade; riding it never did. Repairing a
  translocator or recharging a spent teleporter now asks Novice IV in Temporal. Anyone
  still steps through a working machine, exactly as before: standing on a teleporter
  takes no skill, restoring one is the whole point of the calling. Below the gate the
  interaction stops before a single gear or part is spent, with a word about why. The
  rung is a server config value, and warding plus rust-mob kills are two ungated roads
  up to it.

- The Storm-Warden's deeds go on record. Surviving a temporal storm from its first gust
  to its last without dying, sheltered or not, now writes a per-strength tally to the
  player's own knowledge, and finishing a translocator repair or a teleporter recharge
  writes another. The tallies themselves pay no practice and show nothing off; these are
  the ledgers a Temporal ascension will one day be judged against, and until now the domain
  kept no book at all. Repairing still pays its own practice as it always did. It is the
  counter beside it that is silent, not the deed.

- The storm's first warning now finds each player by their rank, and the ladder is the
  warning. The approaching cues, Temporal Symphony's warning call, bells, fog and
  tremors, or the plain chat line on servers without it, no longer land on everyone at
  the same fixed moment. An Untrained player gets nothing at all: too out of tune with
  the rust and the unbound to feel the signs, the sky simply breaks, and one line
  afterward says the attuned felt it coming. The first rank of Temporal buys the bells
  with seven seconds to spare once the last toll fades, every level after buys about a
  minute more, and a Grandmaster tops out at the familiar quarter hour the game used to
  hand everyone for free. The bell still counts out the storm's strength for every
  rank, by ruling: the toll is predictable, and reading "can I survive this outside"
  from it is the player's own call. The written storm sense arrives in the same breath
  as the bells now, naming the strength from Journeyman up, instead of running a day
  ahead. Temporal Symphony renders every cue exactly as it always did; what changed is who
  receives them and when. Two of its calls are intercepted to do that, and there is a cost
  worth naming: a player whose own window has not opened yet no longer gets the early quake
  cue that Temporal Symphony used to send everyone. That is the gate working as ruled rather
  than a fault, but it is a cue you will notice missing if you are used to it. One config
  switch returns the whole thing to stock.

- Storm resilience works off The Quire. The Temporal rank curve that slows stability
  loss (and speeds it for the untrained) was applied through a stat only
  SpecializedClasses reads, so without that mod the whole resilience line silently did
  nothing. Servers without SpecializedClasses now get the same curve applied directly
  to the vanilla stability tick, losses only, never the recovery; deliberate stability
  spends stay exempt exactly as before. With SpecializedClasses present nothing
  changes, and the two paths can never stack.

- The old maker's mark is not being removed after all. 0.4.38 said the compatibility path for
  marks written before it would be removed in this version, and that a tool stamped earlier
  would fall back to a plain "Made by" line while a Grandmaster piece lost its masterwork line.
  That is withdrawn. The path stays, permanently. Two reasons: the reminder those notes promised
  in the releases leading up to here was never actually written, so nobody was warned; and the
  removal turned out to be messier than the notice described, because a stored older head would
  have started claiming a rank it never held rather than falling back cleanly. A tool forged
  before 0.4.38 keeps its provenance, its buffs and its masterwork line, and no longer needs
  reforging to hold them.

  **Three reasons, where an earlier draft gave two.** The promised reminder was never
  written, so nobody was warned. The delete is not consequence-clean: a stored older head
  would have started claiming a rank it never held, and on a folding tool the promised
  "Made by" fallback would not have printed at all. And the migration that would have
  avoided both does not work, because the dominant reader of the old mark runs client-side,
  so the write would never persist.

- Fruit trees and berry bushes can be learned. Until now the orchard and the hedge earned
  no familiarity whatever, however much of them you picked, so their pages in the Crops
  chapter stood permanently blank while every annual crop filled in. Both open now, and
  both open on one principle: you learn a perennial by propagating it.

  **What changed.** A tree stays a stranger however much fruit you take off it until a
  cutting or graft of your own has taken; from that moment every pick teaches a little
  more. The gate is literal, a check that your own counter for that tree is already above
  zero, and the only thing that can move it off zero is a scion of yours rooting. Trees and
  bushes file under `tree-{mod}-{type}` and `bush-{mod}-{type}`, so a modded orchard keeps
  its own pages rather than being filed under vanilla. The tiers are the crop tiers,
  Acquainted at 2 and Versed at 8.

  **Correction to how the bush rule was described.** An earlier draft of this note said a
  bush needed no cultivation rule because a cutting can only come from a bush someone
  raised. That is wrong on both halves: vanilla lets you clip any bush, wild ones included,
  and the rule is written explicitly. A clip from a bush you raised teaches; a clip from a
  wild hedge does not.

  **One known gap.** The scion's identity is captured when the cutting is placed. A cutting
  already in the ground before this shipped pays grafting practice but opens no tree page,
  because there is no record of what it was.

- Rooting a cutting is worth something. Setting a berry bush cutting and having it take
  now pays Grafting, and clipping a bush pays according to where it grew: a wild hedge
  pays Foraging, a bush you raised yourself pays Cuttings. Propagation was the one part
  of the domain that asked real patience and paid nothing at all for it.

  **What changed.** Grafting is the highest-paying verb in Farming, and it is meant to be:
  no other Farming verb pays more per act. Cuttings pays exactly half of it, and a wild
  clip pays the Foraging gathering rate instead, which is far lower and much more heavily
  damped. The patience is real: a bush cutting matures over two to four months, which on
  The Quire's thirty-day months is sixty to a hundred and twenty days. There is no
  take-or-die roll on a bush; reaching maturity is itself the success.

- Picking an orchard pays for the fruit, not for holding the button. The orchard grant
  fired on any interaction held past the threshold, including one over foliage carrying
  nothing. The game drops fruit on two conditions, held long enough AND ripe, and the grant
  now mirrors both.

  **What changed.** The threshold is vanilla's own 1.1 seconds, not a figure this mod
  invented. Ripeness has to be read before the interaction runs, because a successful pick
  sets the foliage back to plain on its way to handing over the fruit, so checking
  afterwards always finds an unripe tree. This mattered more than it looked: the new tree
  familiarity hangs off the same test and would have inherited the same fault, handing out
  knowledge of a tree for standing in front of an empty one.

  **One thing the fix deliberately does not change.** Practice and knowledge part ways
  here. Picking a wild grove still pays orchard practice forever; only the familiarity mark
  carries the propagation gate. Repeat picking is damped by position and time rather than
  by tree, and the bucket covers a whole vertical column, so working up one tree is one
  context, not one per branch.

- A cultivated mushroom is no longer a forage find. Picking a mushroom off a grow bed or
  a fruiting bag paid Foraging exactly as though it had been found on a hillside, which
  made a shed of vessels a better forager than a day of walking. Wild mushrooms are
  untouched, and they remain the only mushrooms that pay.

  **What changed, precisely.** A mushroom growing out of a bed directly below it, or off a
  bag directly beside it, is read as a harvest. Those are the only two geometries tested:
  a mushroom sitting on top of a bag is not caught, and neither is one merely standing
  beside a bed. The test applies to mushrooms alone, so other plants near a vessel are
  unaffected. Vessels are matched by block code rather than by a hard reference, so TCM
  does not depend on Substrate and the whole test is skipped in a world without it.

  **A cultivated pick now falls out of the Foraging path entirely**, which is worth saying
  because two side effects follow that the first draft of this note did not mention. It no
  longer records a spot in the Forager's Memory, and it no longer runs Patch Stewardship,
  so an untrained player picking off a grow bed no longer wounds the patch, and a ranked
  one no longer earns the stewardship roll. Both are consequences of the same ruling, not
  separate changes.

- The Grower's Eye covers a berry bed's soil too. Nutrient figures under a berry bush
  went on reading in full to anyone who looked, because the game gives berry bushes their
  own kind of farmland and the rank ladder had only ever been fitted to the crop kind.
  The same ladder now applies to both, so an untrained eye reads nothing in a berry bed
  either.

- Anvils stop freezing your game. The first time you looked at an anvil in a session, the game
  could lock up while it worked out which anvil tier every castable tool in the pack needs, and
  on a large modlist it sat there long enough to look like a crash. Then it happened again at
  the next anvil tier, and every session after. That work is now done once and remembered, so
  the first look is instant. The Quire's players have had this since August through the server's
  own patch mod, and it moves into the Almanac here because a singleplayer world loads no server
  patch mod and was left with the freeze. The fault is Smithing Plus's own, reported upstream
  with the fix offered; when it lands there, this stops mattering and comes out again.

### Release staging: what goes on the server, and in what order

Nothing in this section is deployed. The Quire runs `thequire_0.1.33` and
`almanactcm_0.4.40` and stays there until 0.5 ships. Recorded here on 2026-08-24 after an
Arts deploy went to the live server ahead of the release and was reverted the same hour.

**Upload set.** All of it lands together or none of it does; the pack patches and the mods
they patch are one unit.

**THE ARTS CHAIN IS RETIRED (RULED 2026-08-25).** Core of Arts, Art of Growing and the
Breeding Addon do not go on the server, now or later. A successor is being written in
house instead; see `docs/design/2026-08-25_successor-mod-brief.md`. Three reasons, in
weight order: the suite has no licence of any kind, so it cannot be forked or extended
legally (confirmed six ways on 2026-08-25, GitHub API `license` null, `/license` 404, no
LICENSE anywhere in the tree, none in the shipped zips, none on the ModDB page); its last
commit was 2025-07-06; and its Breeding Addon is where 148 of the pack's 177 crop ladders
came from, which is the complexity this release is trying to shed rather than adopt.

**The live server never received it.** The 2026-08-24 deploy was reverted the same hour,
so retiring it costs the live world nothing and there is no world-state migration. The
test installation does hold it, and its sized blocks orphan when it is pulled, which is
moot because that world is being wiped anyway for the thirteen-family key change.

| # | File | From | Replaces | Why it cannot go alone |
|---|---|---|---|---|
| 1 | `IFFallow_1.0.4.zip` | `~/Downloads` | new | modid `invfarming`, display name "Involved Farming", ModDB page "Involved Farming: Fallow". Four names, one mod; the modid is the only one patching resolves against. Adds a fallow step after every harvest. Must land at or before 2, because thequire 0.1.36 patches `FallowPlacer` onto the ten Biodiversity: Crops plants upstream does not cover and gates those ops on this modid: without it they hold back and the pack's own crops silently skip fallow |
| 2 | `thequire_0.1.36.zip` | pack `Releases/` | `thequire_0.1.33.zip` | carries the five `far-comb-*.json` files. 0.1.36 adds the bdcrop fallow patch for 1 |
| 3 | `precisionknapping_v1.4.3.zip` | `~/Desktop/vs-quire-mod-review` | new | ruled 2026-08-22. Enters on its own terms, no rank scaling of its mechanics. Order-independent of the rest; listed here so the set is one list |
| 4 | `horseplow-1.0.0.zip` | Ingenium-test `Mods/` | new | reviewed and play-tested 2026-08-26. Zero Harmony patches; cannot touch soil sickness, which is written at plant and harvest and never at till. Order-independent, but it special-cases `invfarming` by name, so 1 should be present when it lands |
| 5 | `almanactcm_0.5.0.zip` | TCM `Releases/` | `almanactcm_0.4.40.zip` | rebuilt 2026-08-25, thirteen-family taxonomy and the deferred sickness writer |
| 6 | `almanacilluminated_0.3.0.zip` | Illuminated `Releases/` | `almanacilluminated_0.1.4.zip` | TCM gates on `MinIlluminatedVersion`. Was 0.2.0 when this table was written; the perennial and mushroom work took it to 0.3.0, so confirm the gate value against the zip before uploading |

**What goes dormant rather than broken.** Every AoG-dependent patch op already carries
`dependsOn: {"modid": "aogbreedingaddonpatch"}`, so it self-disables with the mod absent
and nothing errors. That covers all 156 ops of `far-comb-aog-ladder.json` and two ops in
`far-comb-storage.json`. The bdcrop and DAR ops in the other comb files are gated
separately and still apply. Leave those files in place: they cost nothing dormant and
they are the reference if the successor ever wants that tuning back.

**The whole set is already assembled and running at
`%APPDATA%/Translocator/Installations/Ingenium-test/Mods/`.** That installation holds all seven
files together and is the reference for what the server should look like after deploy. Anything
superseded there is renamed `.superseded` or `.disabled` rather than deleted, which is the same
discipline the server deploy needs.

The 0.5.0 build is verified current rather than assumed, re-verified 2026-08-25. Its
`AlmanacTcm.dll` carries the multi-family soil sickness (`Fams`, `Worst`, `Migrate`,
`LastCreditDay`), the retuned knobs (`SickAccrualPerHarvest`, `SickCleanBelow`,
`SickMaxSpeedPenalty`), day-credit familiarity (`far-cropday-`, `FamMaxCreditsPerDay`,
`FamKinCeiling`), the two-channel Grower's Eye (`far-eye-crop-figures`,
`far-eye-sick-full`/`-rough`), `/tcmsoil`, and the `soil sickness: growth penalty hooked` bind
line. Added 2026-08-24 and 25: the client sickness mirror, the fallow-rate fix, storage
compaction, both soil stabilisers (suppressive soil on the bare rate, biofumigation by hoe), and
the rest-time readout. Each zip is built into the test world directly and copied back into
`Releases/` afterwards, so the archived artifact and the tested one are the same bytes.

**One config caveat, and it only bites a world that has already run a 0.5 dev build.** A saved
`ModConfig/almanactcm/global.json` always beats a changed C# default, so a knob retuned after its
first boot does not reach that world. The live Quire has never run any of these builds, so every
`Sick*` key is absent there and it picks the shipped defaults up cleanly on first start. A tester
who booted an earlier 0.5 build needs the key deleted or edited by hand;
`SickFertilityDecayBonus` is the one that moved, 0.15 to 0.50.

**Order at deploy time.** Upload every new zip FIRST, then remove the superseded ones, then
restart. Never remove a running server's own zip before the restart: the live server
advertises the mod set it LOADED, so a client that lacks `thequire_0.1.33` downloads that
file from disk on connect, and deleting it early can strand a first-time or
cache-cleared join. That is the mistake this section exists to prevent.

**Verify before restarting:** exactly one zip per modid in `data/Mods`. Two versions of the
same modid is the "Assembly already loaded" hazard, and it bites at startup, not at upload.

**World-state warning, decide before the restart.** No longer about Art of Growing, which
is retired and never reached the live world. The remaining reason this wants a wipe is the
thirteen-family taxonomy: soil sickness stores its levels per tile keyed by the family
NAME, and the eight hand-cut buckets were renamed to the real botanical families on
2026-08-25 with no migration written. Any world already holding 8-family sickness data
orphans those entries. They decay and self-prune rather than corrupting anything, so the
practical effect is a soft reset of soil sickness, but it is still a reset. Given the
pack's season-wipe balance policy this wants to land AT a wipe.

**What retiring Arts costs the Grower's Eye, stated plainly.** Three readouts were built
on the shape of AoG's curve and stop firing on carrot, onion, parsnip, cabbage and turnip
once those revert to vanilla:

- `far-eye-crop-seedfork`, the two-peak reveal ("It bears best at 7 of 11, near 11; run it
  to 11 instead and it gives seed and no food"). It gates on `FoodOrSeedNeverBoth`, and
  vanilla carrot drops 1.2 seeds AND 11 carrots at stage 7, so the fork does not exist.
- `far-eye-crop-goingover` needs a decline window after peak. Vanilla's peak IS its last
  stage, so there is nothing to go over.
- `far-eye-life-bolt` describes grow-bear-bolt. Vanilla carrot is RIPENS, not BOLTS.

`turnfork` and the leaf-then-head lines survive, because those ride DAR's TRANSFORMS crops
rather than AoG's. Soil sickness, familiarity, the comb, N-fixation, biofumigation and
cut-and-come-again are all unaffected: they read the live drop tables and adapt.

This is a real thinning of the readout on the five crops players grow most, and it is the
strongest argument for the successor being worth building rather than a nice-to-have.

## 0.4.40 (hotfix, released 2026-08-21)

One fix, nothing else. The trough breakage was reported against the 0.4.39 build and
its fix landed hours after 0.4.39 deployed.

- Marked produce feeds troughs again. The trough compares feed with the game's standard
  ignore-list, which does not know our marks, and every vanilla trough recipe names an exact
  item. So the moment your rank put a "Grown by" line on your harvest, that harvest stopped
  fitting the trough: marked grain bounced off an empty trough, and marked and plain crops of
  the same kind refused to share a filled one, in both directions. Which crops failed depended
  on your rank when each was picked and on what the trough already held, which is why it looked
  arbitrary (reported by LauCaRo, 2026-08-21). The trough is mark-blind now, and feed sheds its
  mark as it goes in: a trough launders nothing, the animal reads no tooltip, and feeding has
  always been paid by the FILLER's hand, never the crop's pedigree. Only the portion that enters
  loses its mark; the stack in your hand keeps its keeping. Troughs filled with marked feed
  before this fix clean themselves the first time anyone touches them.

## 0.4.39 (released 2026-08-21)

- Finishing a knit no longer ends your session. The Tailor's Mark stamp looks through your
  inventories for the garment you just made, and it looked through all of them, the creative
  inventory included. On a dedicated server that one has no tab built, so asking it how many
  slots it holds throws, and an exception thrown inside a Harmony postfix takes the player's
  connection with it ("Threw an exception at the server"). Observed live on The Quire
  2026-08-20. The creative inventory is skipped outright now, and any other inventory that
  refuses to be read is logged and passed over: a cosmetic mark must never cost a session.

- The retort finally teaches. `is-first-retort` targeted `retortchamber*`, but Industrial
  Story registers the block as `retortsmelter` (the blocktype FILE is retort-chamber.json;
  the code field inside is what counts), so the trigger never fired and the smelters-yard
  retort chapter never revealed for anyone. Both patterns corrected.
- Cookware no longer earns a cook's mark. On the cooksInto path (candles, potash, glue,
  and modded pot chemistry) vanilla parks the VESSEL in the firepit input slot and the
  product in cooking slot 0; the meal-pot stamp picked the changed slot and marked the
  pot itself ("Carelessly cooked" dirty pots, surfaced by Conjunction's rust-touched pot
  2026-08-17). The stamp now redirects from any cooking container to the actual product.
- Alchemical matter is ALC, never COO (ruled 2026-08-17). Item types may declare
  `attributes.tcmCraftDomain: "ALC"` (Conjunction's reagents do); grinding them at the
  quern and working them at the pot then banks the new ALC `reagentwork` technique and
  abstains from COO/FAR entirely: no milling credit, no cook's mark, no serving proc.
  ALC small-m rises to 3 with an ALC-matter supplier installed; the available-technique
  clamp keeps other servers unchanged.

- A dish keeps both names now (ruled 2026-08-18, superseding 0.4.38's cook-displaces
  rule). The grower's line renders above the cook's in the ordered block, so a plate says
  who grew it and who cooked it. The numbers do not move: the cook's hand still governs
  how a dish keeps and feeds, and the grower's effect stays on raw produce and ingredients.
- One hand, one line. When the same player grew and cooked, the two lines fold into
  "Grown & cooked by". Assembled tools fold the same way: a tool forged, hafted and bound
  by one maker reads "Forged, hafted & bound by" instead of three lines. Grandmaster forms
  never fold: Heirloom of, Signature dish by and a masterwork head each keep their own line.

- The fold reaches the common tool. An assembled tool usually carries its maker's own
  mark, which used to render separately from the part lineage, so one maker throughout
  still read as two lines. When the tool's maker also made the handle or the binding
  (and the mark is below Grandmaster), the forged credit now folds into the lineage
  line, quality figure and all: "Forged, hafted & bound by X (+12% durability)". A
  masterwork still keeps its own line.

- The Grandmaster signature promises nothing. "Signature dish by {name}. It will keep."
  loses its second sentence: the freshness line directly above already states the composed
  keeping figure, so the prose could only repeat it or, on a pie, contradict it. One line
  now serves every dish and the separate pie wording is retired.

- A shattered quench taught you nothing, and now it really does not. Practice was paid
  from the cooling tick, which runs before the piece is out of danger, so a blade that
  burst in the barrel still banked the work (and said so, since practice notes are on by
  default). The credit moved to the settle, which vanilla reaches only on a quench that
  held. Same amount, same repeat rules, paid on success.

- Practice stops at Master IV, for everyone. A class born to a trade could climb that
  trade all the way to Grandmaster on practice alone, silently, with no commission, no
  masterwork, no teaching and no cap, while every other class stopped at Master IV. That
  is the design inverted: Grandmaster is a declared ascension and nobody skips it, least
  of all the class born to the trade. Positive affinity keeps what it was always for, an
  earlier start and a faster daily fill. No rank already attained is touched. A ceiling
  only discards incoming practice, so anyone standing at Grandmaster stays there.

- A dormant calling keeps what it earned. Three callings exist only while another mod
  does: Glassmaking, Arcana and Beekeeping. If that mod went missing, loading your save
  put the rank and the banked practice through guards written for gameplay, which zeroed
  both and wrote the zeroes back to disk. One login without Rustbound Magic and an
  Arcana rank was gone for good, whether or not the mod ever came back. Restoring a save
  is not the same act as earning, so it no longer takes the earning path. The guards
  themselves are unchanged: a dormant calling still banks nothing and still cannot climb.
  A rank already lost to this cannot be recovered, since the save on disk holds nothing
  to restore.

## 0.4.38 (released 2026-08-16)

**Living document.** Updated as work lands, not written at release. Everything below is
measured against 0.4.37, the build currently live on The Quire.

### Added

**Provenance follows food all the way to the plate.**

A Grandmaster's rice used to lose everything the moment it became flour. Marks now survive
processing: milling at a quern, baking in a clay oven, and any recipe on the crafting grid
carry the maker's mark onto whatever comes out, so a loaf remembers the field it grew in and
the hands that shaped the dough. Where several marked ingredients go in, the highest-ranked
of each kind comes out, one name per trade.

Two rules keep it honest. The cook's mark **replaces** the grower's on anything edible: no
matter how well a crop was raised, a bad cook still ruins it and a great one gets more out of
it, so a finished dish carries the cook and nothing else. And a marked stack still stacks
with itself, which was the whole reason milling a full sack of grain had to work.

**A skilled cook's meals feed you better.**

Meals carry a satiety bonus alongside the slower spoilage.

**Pies made a different bargain.** A pie's high satiety has always been priced by how fast it
rots, so pies take the satiety bonus in full and give up the slow-spoil signature: a master's
pie feeds more and rots honestly, at its natural rate. Careless baking still ruins one, the
same as any other dish. Pastries and other single-serving foods carry the mark and the
spoilage effects but no satiety bonus.

### Fixed

**The Potter's Mark belonged to whoever lit the kiln.**

Shaping a crock and handing it to somebody else to fire gave *them* the mark. It now belongs
to the potter who shaped the clay, stamped when the last piece is placed and carried intact
through the firing, whoever lights it. Lighting the kiln still earns the firing practice; the
two are separate.

The mark is also now limited to ware that can actually use it, meaning the vessels that hold
food: the crock and the storage vessel. Molds, tiles, shingles, bullets, bowls and flowerpots
no longer carry a decorative line, which also keeps them stacking with everybody else's.

**A masterwork storage vessel preserved nothing.**

It said "it keeps what it holds" and it did not. Storage vessels and crocks are built on two
different foundations in the game and only the crock's was ever wired up, so a vessel showed
the potter's line and the percentage while its contents spoiled at the ordinary rate.

The vessel now preserves for real, and its own "Stored food perish speed" panel moves with it.
Rice flour in a pair of identical vessels, measured: 83 days in a Grandmaster's, 64 days in an
Untrained potter's.

Worth knowing which way that cuts. An UNMARKED vessel is neutral. A vessel thrown by an
Untrained potter is worse than neutral, because sealing badly is the Untrained penalty, and the
mark now lands when the clay is shaped rather than when the kiln is lit. Early vessels will
carry it.

**Clayforming never granted a single point of practice.**

The Pottery skill listened for an event the game only raises for ware that is handed straight
to you. Every clay item in the game is set down on the ground instead, so bowls, crocks,
crucibles, flowerpots, jugs, lamps, planters, pots, storage vessels, molds and watering cans
all granted nothing. Pottery's main verb has been dead since it shipped. It is now measured
where the ware is actually produced.

**A cook's mark vanished when the serving emptied the pot.**

Filling a crock from a pot lost the mark, while filling a bowl from the same pot kept it. It
looked like the crock was at fault; it was the pot. A crock takes four servings and a bowl
takes one, so the crock drained the pot dry, and an emptied pot is swapped for a fresh empty
one that remembers nothing. A bowl filled from a pot holding its last serving lost the mark
the same way. The mark is now read before the pot can be emptied.

**Spoilage figures on marked food were telling you the wrong number.**

When more than one Almanac mark sat on the same item, each domain printed its own spoilage
effect as though it were the whole story. A dish both grown and cooked by Grandmasters
showed "spoils 30% slower" twice, when the two effects multiply and the real figure was
about 51%. Worse in the other direction: an Untrained cook working a Grandmaster grower's
produce showed "spoils 15% faster" and "spoils 30% slower" at the same time, when the true
result was roughly 19.5% slower.

The per-mark spoilage clauses are gone. The number now rides the game's own freshness line,
which has always carried the combined truth because it divides the remaining fresh hours by
the fully composed rate. That line is annotated with what the Almanac contributed, so you
see one honest figure instead of two misleading ones.

**Untrained cooking says so again.**

Food cooked by someone with no Cooking rank spoils faster, and for a short while that
penalty applied with nothing on the item to explain it. Untrained dishes now read
"Carelessly cooked" in red.

It deliberately carries no percentage. The mark line tells you *why* the food is worse; the
freshness line above it tells you *by how much*, and that one is the composed figure across
every Almanac effect on the item, so the two can never disagree. If a server tunes the
Untrained penalty away entirely, the line does not appear.

**Reaching the top rank announced "Grandmaster I".**

Grandmaster has been terminal and unnumbered since the 2026-07-15 ruling, but an older copy
of the rank-naming code still appended a sub-level numeral to it. The rank-up line and the
ledger now both read "Grandmaster".

**Items carrying more than one maker's mark read as one block.**

A crock thrown by one Grandmaster and filled by another carries two marks. Those used to
render as two separate paragraphs with a blank line stranded between them, in an order
neither you nor the mod chose. They now sit together as a single block, in a fixed order
that follows the chain of making: what it was grown or made from, then what was done to it,
then the vessel holding it. A crock of stew is a stew first.

### Changed under the hood

Nothing in this section changes how anything plays. It is recorded because one item has a
deprecation attached to it.

**Metalworking maker's marks now store a rank level rather than a rank band.**

A finished piece froze its maker's standing as a band (Journeyman, Master, Grandmaster),
which threw away which of the four steps inside that band the smith actually held. It now
stores the level itself, so a Journeyman IV's work is distinguishable from a Journeyman I's.

Nothing visible changes: the provenance line, the durability bonus and the Grandmaster edge
all read the same as before, because those are still decided per band by design.

**Deprecation.** Marks written before 0.4.38 use the old attribute and are read through a
compatibility path, so tools in existing singleplayer worlds keep their provenance and their
buffs. That compatibility path will be **removed in 0.5.0**. Releases leading up to 0.5.0
will carry a reminder. After removal, a tool stamped before 0.4.38 falls back to a plain
"Made by" line and keeps its durability bonus, but a Grandmaster piece loses its masterwork
line and its wear resistance. Reforging it under 0.4.38 or later re-stamps it in the new
format.

**One arbiter owns the provenance block.** Seven domains each carried their own patch on the
same tooltip method, every one claiming last place in the queue. With nothing to break the
tie, their order came from the order the runtime happened to load the classes, which is
stable for a given build and can shift when an unrelated class is added. Each also added its
own blank line, so the spacing grew with the number of marks. They are now seven plain
functions feeding a single arbiter that owns order and spacing, which also gives the mod its
first vantage point on all of an item's marks at once. That matters for the one preservation
figure still stated per domain, on crocks, which now has somewhere a rule could live.

**Other internal work.** Rank boundaries were spelled a dozen different ways across the mod
and now resolve from a single definition, so changing the shape of the ladder can no longer
desync one domain from another. The ladder's own documentation was corrected in code and in
five design documents; it describes 18 states topping out at level 17, which is what the
engine has always done. A leftover attribute that was written on every marked tool part and
read by nothing is no longer written. One redundant rank test in the Engineering overheat
readout was removed.

### Known, not yet fixed in this build

- **Overheat ignition stops early.** When an overdriven wooden part ignites, the rest of
  that tick's sweep is abandoned, so other overheating parts skip their check and their
  discharge until the next half second. It does not crash and it does not spam the log; on a
  busy line it makes ignitions quietly self-throttling.
- **Rank-up banner can be lost.** Disconnecting within five seconds of an overnight
  consolidation discards the banner permanently. Ranks themselves are correct and persisted;
  only the ceremony is missed.
- **Install guidance is stale.** The mod description advertises Illuminated 0.0.14 or newer,
  but the code requires 0.1.4. Anything between satisfies the description and then trips a
  version error in the log. *FIXED in 0.4.39: modinfo now states 0.1.4 and twenty-two domains,
  matching the runtime gate.*

### Open questions

- Which other Untrained penalties across the domains are currently invisible on the item
  they affect. Cooking is done; the rest get looked at as they come up. The standing rule is
  that a penalty which changes the rules has to name itself on the item, and that the reason
  and the magnitude live on separate lines so neither can contradict the other.

---

## 0.4.37 and earlier

Not yet backfilled. Release history lives in `Releases/` and in the commit log.

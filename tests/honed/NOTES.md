# Honed combat compatibility fix

2026-11-23, Codex. Implements the existing +1 Honed design; no balance ruling changed.

## Cause and fix

Inspected CO Fork 0.18.9 and Overhaul Lib Legacy Compatibility 1.2.15 release DLLs.
The same mismatch exists in the previously inspected Legacy Compatibility 1.2.5.
TCM's old `MeleeDamageType.ResolveDamageTypeData` postfix added Honed to the outgoing
packet's armor-piercing tier. The server independently builds attack limits from weapon
JSON and `ItemStackMeleeWeaponStats.ArmorPiercingBonus`. It never called that postfix.
If Honed pushed the packet above the maximum across configured attacks, the entire hit
was rejected with `armor-piercing-too-high` before applying damage.

The replacement postfix composes Honed into `ItemStackMeleeWeaponStats.FromItemStack`.
Both packet creation and server validation consume these stats. The old hit-only hook is
removed, so the bonus is counted once. A closed generic Harmony postfix uses the actual
CO return type; a boxed copy changes only the armor-piercing field and preserves every
other field. Reflection handles are cached per result type. Registration validates the
method/field shape and readonly-copy write support before binding; unsupported versions
retain the existing vanilla-tier fallback with a warning.

The server sends its normalized Honed knob in `ClientConfigPacket` field 9. Client state
is session-local and adds zero until that packet arrives. Zero and nondefault bonuses
round-trip correctly. Negative/nonfinite server values disable the bonus. Server config
changes require reconnecting clients to receive the join-time mirror.

No saved attributes change: the Honed flag remains authoritative; CO's saved
`armorPiercingBonus` remains owned by its other bonuses, including tinkering and riposte.
Under-ranked reforge stripping takes effect on the next stat read. Durable and unmarked
items receive no new bonus. The vanilla-only path is unchanged. CO still has no build-time
dependency in the production mod.

## Validation

- The 0.6.5 candidate built in Debug and Release against Vintage Story 1.22.7.
- `tests/honed` passed 72 checks using the compiled TCM postfix, actual CO readonly stats
  type, game Harmony, VS ItemStack, and protobuf serialization. Covers 0/1/3 bonuses,
  all other stat fields, existing AP bonuses, repeated reads, untouched saved attributes,
  stripping, Durable, invalid config, and before-sync behavior.
- A separate dedicated-server smoke test loaded the release ZIP with CO Fork 0.18.9,
  Overhaul Lib 2.0.10 and Legacy Compatibility 1.2.15. A simulated player used CO's
  attack-packet builder with the registered scrap blade. CO's server handler accepted
  both attacks against separate spawned European hares. Each hare went from 4 HP to
  0.5 HP. The ordinary blade sent AP 0 and the Honed blade sent AP 1. The fixture
  supplied the player in process, so a connected client and the reporter's saved weapon
  remain separate multiplayer checks.

## Required in-game smoke test

Install matching patched TCM on client and server and restart both. Keep the same CO stack.

1. With the same player and mob type, compare an ordinary weapon and its existing Honed
   equivalent. Both must reduce health; no `armor-piercing-too-high` rejection for Honed.
2. Test armored and unarmored targets, main hand and supported offhand attacks, dedicated
   multiplayer and singleplayer. Confirm Honed improves armor penetration as designed.
3. Test Honed with Needle Point and a perfect-parry riposte; bonuses must coexist and
   the temporary riposte must expire normally.
4. Repeat with server `MET.json` bonus `honedArmorPierce` set to 0 and 3, restarting and
   reconnecting after each change. Confirm ordinary and Durable items remain unaffected.
5. Reforge below the maker's rank: removing Honed must remove its AP contribution.
6. Without CO, check that the existing vanilla Honed tier effect still works.

The release candidate is packaged locally under `Releases/almanactcm_0.6.5.zip`.

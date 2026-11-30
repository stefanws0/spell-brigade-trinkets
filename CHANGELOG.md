# Changelog

## 0.1.3
- Buff icons now sit right next to the game's health bar, at its height. The position is measured from the game's own health bar (its exact screen rectangle, at any resolution, ultrawide included) instead of being guessed, the same way the Minimap measures the HUD.
- Seconds left are shown as a small badge on the icon, like the level number on the spell slots.
- Hidden or faded-out HUD panels and the long XP bar no longer push the icons away.

## 0.1.2
- Fixed a game error when picking up a Giant Cap or Mana Spring. The game's buff effect had no entry for those stats, threw, and then never removed the buff, so it stayed for the rest of the mission. The mod now gives the game's buff effect player an entry for every stat trinkets use.

## 0.1.1
- The buff icons no longer sit on top of the health and spell bar. They now go beside the game's health bar (right side by default, `Look.HudSide` to switch), and slide further out on their own when other HUD art is in that spot.
- The pickup banner sits centred just above the bar.
- Debug screenshots (Ctrl+F11 and the automatic ones) work again.

## 0.1.0

- First version: Swift Feather, Haste Rune, Giant Cap, Ward Charm, Mana Spring, Lucky Clover and Gold Pouch.
- Elites drop them (25%), and one appears on the map every 75 s (at most 3 lying around; they fade after 90 s).
- Buff icons with timer rings, a pickup banner, and a glow under buffed wizards.
- Test hotkeys (Debug.TestHotkeys): Ctrl+T drops the next trinket, Ctrl+Shift+T drops all seven, Ctrl+F11 saves a screenshot.

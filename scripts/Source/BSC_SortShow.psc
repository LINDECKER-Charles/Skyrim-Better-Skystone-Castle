ScriptName BSC_SortShow Extends ObjectReference
{What the player sees and hears while the castle sorts what he dropped: one of these stands at each place where that happens. Looked up by FormID, so that a chest
or a register that a save already holds finds it too. Both functions return at once, and do nothing in a plugin that does not have the place.}

; The sorting cart of the crafting wing.
Int Function Cart() Global
	Return 0x0F0340
EndFunction

; The book return of the Great Library.
Int Function BookReturn() Global
	Return 0x0F0341
EndFunction

; The register at the entrance of the Collection Hall.
Int Function CollectionHall() Global
	Return 0x0F0342
EndFunction

; The register at the entrance of the Deep Armory.
Int Function DeepArmory() Global
	Return 0x0F0343
EndFunction

; When the sorting really begins: never while a menu holds the game still.
Function Play(Int aiPlace) Global
EndFunction

; When it is over. The show ends by itself, not before it could be seen.
Function End(Int aiPlace) Global
EndFunction

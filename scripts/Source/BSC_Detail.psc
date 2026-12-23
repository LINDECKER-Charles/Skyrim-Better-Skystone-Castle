ScriptName BSC_Detail Hidden
{The level of detail of the castle, from 0 (everything) to 3 (the least), for the computers that find it heavy. A taste of the player, not a purchase: it costs
nothing, and starting over leaves it alone. Here is only what the level is and what the plugin has for it; BSC_DecorThemes makes the castle follow it, and the
places of the Great Library see to themselves. Everything is looked up by FormID: a plugin without these records is at level 0.}

; BSC_DetailLevel. Whatever is not a level counts as 0.
Int Function Level() Global
	GlobalVariable Setting = Game.GetFormFromFile(0x0F00B0, BSC_Hall.PluginName()) as GlobalVariable
	If !Setting
		Return 0
	EndIf
	Int Value = Setting.GetValueInt()
	If Value < 0 || Value > 3
		Return 0
	EndIf
	Return Value
EndFunction

; Level() == 3, in fewer steps: each place of the Great Library asks it.
Bool Function HidesBooks() Global
	GlobalVariable Setting = Game.GetFormFromFile(0x0F00B0, BSC_Hall.PluginName()) as GlobalVariable
	Return Setting && Setting.GetValueInt() == 3
EndFunction

; Only writes the level, for a menu that is still open: the castle follows with the next pass of the works, so call BSC_Works.ApplySoon() afterwards.
Function SetLevel(Int aiLevel) Global
	GlobalVariable Setting = Game.GetFormFromFile(0x0F00B0, BSC_Hall.PluginName()) as GlobalVariable
	If !Setting
		Return
	EndIf
	If aiLevel < 0 || aiLevel > 3
		aiLevel = 0
	EndIf
	Setting.SetValueInt(aiLevel)
EndFunction

String Function Name(Int aiLevel) Global
	If aiLevel == 1
		Return "Jarl's Comfort (high)"
	ElseIf aiLevel == 2
		Return "Thane's Measure (medium)"
	ElseIf aiLevel == 3
		Return "Hearth and Bread (low)"
	EndIf
	Return "High King's Splendor (full)"
EndFunction

; For the line at the foot of the menu.
String Function Describe(Int aiLevel) Global
	If aiLevel == 1
		Return "The big books of the decoration become simpler ones with the same covers, and the great beams of dust go. Nothing you own changes."
	ElseIf aiLevel == 2
		Return "Close to half of the clutter goes: books, bottles, dishes, pots, plants, and with them the few plants and sacks of flour to pick on the shelves. A few fires cast no shadow any more. Nothing you own changes."
	ElseIf aiLevel == 3
		Return "A little more of the clutter goes, and the mists too. With Papyrus Extender, the glass books of the Great Library hide: their places still take the books. Nothing you own changes."
	EndIf
	Return "Everything shows. If the castle is too heavy for your computer, choose a lower level. It is free, and you can come back at any time."
EndFunction

; ---- What the plugin holds for it. Each may be None.

; BSC_DetailLayers: the layers of clutter that are thinned, the big books first.
FormList Function Layers() Global
	Return Game.GetFormFromFile(0x0F00B1, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_DetailAlways: entry n shows up to level n. Its pieces stand whatever is owned.
FormList Function Always() Global
	Return Game.GetFormFromFile(0x0F00B2, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_DetailA, in the order of the layers: a quarter of each, or more so that no shelf looks empty.
FormList Function Quarter() Global
	Return Game.GetFormFromFile(0x0F00B3, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_DetailB, in the same order: what makes it up to a half.
FormList Function Half() Global
	Return Game.GetFormFromFile(0x0F00B4, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_DetailC, in the same order: the rest, for the layers of big books only.
FormList Function Rest() Global
	Return Game.GetFormFromFile(0x0F00B5, BSC_Hall.PluginName()) as FormList
EndFunction

; Says that the glass books need Papyrus Extender to hide.
Message Function GlassStays() Global
	Return Game.GetFormFromFile(0x0F00B6, BSC_Hall.PluginName()) as Message
EndFunction

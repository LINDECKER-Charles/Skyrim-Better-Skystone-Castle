ScriptName BSC_ArcanaeumMove Extends ObjectReference
{A bookcase of the Great Library, out of sight until it holds something: what the bookcases of the former Skyshard Arcanaeum held. That room was in the
Collection Hall until 2026-12-23, and the player could store things there.}

FormList Property Retired Auto
{The bookcases of the former room: out of sight, still in the plugin.}

BSC_ArcanaeumMove Function Get() Global
	Return Game.GetFormFromFile(0x0F0064, BSC_Hall.PluginName()) as BSC_ArcanaeumMove
EndFunction

; Asked on one load only, the first with this version. The version brings the bookcase too, and its script may come a moment after the load.
Function Fetch() Global
	BSC_ArcanaeumMove Bookcase = Get()
	Int Tries = 50
	While !Bookcase && Tries > 0
		Tries -= 1
		Utility.Wait(0.1)
		Bookcase = Get()
	EndWhile
	If Bookcase
		Bookcase.Take()
	EndIf
EndFunction

; Only for a save that comes from an earlier version: a bookcase that nobody opened holds the books of the game, and a new game has no claim to them.
Function Take()
	Int Index = Retired.GetSize()
	While Index > 0
		Index -= 1
		ObjectReference Bookcase = Retired.GetAt(Index) as ObjectReference
		If Bookcase
			Bookcase.RemoveAllItems(Self, True, True)
		EndIf
	EndWhile
	If GetNumItems() > 0
		Enable()
	EndIf
EndFunction

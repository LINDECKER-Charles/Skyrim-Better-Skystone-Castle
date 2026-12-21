ScriptName BSC_Works Extends Quest
{Progress of the castle: everything that can be bought, and the state that follows from it.}

BSC_Purchase[] Property Sections Auto
BSC_Purchase[] Property Merchants Auto
BSC_Purchase[] Property Decors Auto
{Styles with a price. The free ones are only known to the rooms.}
BSC_DecorSlot[] Property Slots Auto
{Every slot of every room.}
GlobalVariable Property AllFree Auto

; BSC_WorksQuest
BSC_Works Function Get() Global
	Return Game.GetFormFromFile(0x020000, BSC_Hall.PluginName()) as BSC_Works
EndFunction

; References of a plugin that has just been added to a save may not have their scripts yet: the first pass waits.
Event OnInit()
	ApplySoon(1.0)
EndEvent

Event OnUpdate()
	Apply()
EndEvent

; Updates only run once the game is unpaused, so a menu never waits for the whole castle.
Function ApplySoon(Float afDelay = 0.1)
	RegisterForSingleUpdate(afDelay)
EndFunction

Function Apply()
	ApplyAll(Sections)
	ApplyAll(Merchants)

	Int Index = Slots.Length
	While Index > 0
		Index -= 1
		Slots[Index].Apply()
	EndWhile
EndFunction

Function ApplyAll(BSC_Purchase[] akPurchases)
	Int Index = akPurchases.Length
	While Index > 0
		Index -= 1
		akPurchases[Index].Apply()
	EndWhile
EndFunction

Function BuildAll()
	SetAllOwned(True)
	ApplySoon()
EndFunction

; The gold spent is not given back. Reset is already a function of every quest.
Function StartOver()
	SetAllOwned(False)

	Int Index = Slots.Length
	While Index > 0
		Index -= 1
		Slots[Index].StartOver()
	EndWhile
	ApplySoon()
EndFunction

Function SetAllOwned(Bool abOwned)
	SetOwned(Sections, abOwned)
	SetOwned(Merchants, abOwned)
	SetOwned(Decors, abOwned)
EndFunction

Function SetOwned(BSC_Purchase[] akPurchases, Bool abOwned)
	Int Index = akPurchases.Length
	While Index > 0
		Index -= 1
		akPurchases[Index].SetOwned(abOwned)
	EndWhile
EndFunction

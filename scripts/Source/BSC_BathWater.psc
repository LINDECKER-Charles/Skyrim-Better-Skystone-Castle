ScriptName BSC_BathWater Extends ObjectReference
{Water of a bath: stepping in does what the towel beside it does, once in a while, and undresses the player.}

BSC_Refreshment Property Bath Auto
{The towel: it keeps the time of the last bath.}
Spell Property Undressing Auto
{What the castle undresses people with, in the bath whose own trigger is gone. None where it still has one.}

Event OnCellAttach()
	BSC_Bather.Look()
EndEvent

; No property for the bather: the water of a save made before it existed would keep it empty.
Event OnTriggerEnter(ObjectReference akActionRef)
	; The triggers of other mods in the same water count too.
	If !(akActionRef as Actor)
		Return
	EndIf

	BSC_Bather Bather = BSC_Bather.Wake()
	If akActionRef == Game.GetPlayer()
		If Bather
			Bather.Enter()
		EndIf
		Bath.Enter()
	Else
		If Undressing && !(akActionRef as Actor).IsInCombat() && !IsLeftToOther()
			Undressing.Cast(akActionRef, akActionRef)
		EndIf
		If Bather
			Bather.WatchPeople()
		EndIf
	EndIf
EndEvent

Event OnTriggerLeave(ObjectReference akActionRef)
	Actor Who = akActionRef as Actor
	If Undressing && Who && Who != Game.GetPlayer()
		Who.DispelSpell(Undressing)
	EndIf
EndEvent

; Diziet's Player Home Bath Undressing, its part for the castle: optional.
String Function OtherName() Global
	Return "dz_skystone.esp"
EndFunction

; The trigger of that mod over the bath of the Company Hall: never two of them for one person. Our patch for that mod switches it off.
Bool Function IsLeftToOther()
	If !Game.IsPluginInstalled(OtherName())
		Return False
	EndIf
	ObjectReference Theirs = Game.GetFormFromFile(0x000C06, OtherName()) as ObjectReference
	Return Theirs && !Theirs.IsDisabled()
EndFunction

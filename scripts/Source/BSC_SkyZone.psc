ScriptName BSC_SkyZone Extends ObjectReference
{Light of a hold in the Skyshard Observatory, on the map and in the sky. This marker shows its outline, its beam and its constellation as
soon as one of its Skyshards is found; the other one makes them shine once they all are. Both start hidden: BSC_SkyshardMap calls Show().}

ObjectReference Property WholeMarker Auto
Int[] Property Members Auto
{Places of its Skyshards in the lists of the map.}

Function Show(Bool[] akFound, Bool abLit, Bool abAll)
	Int Missing = Members.Length
	Int Index = Members.Length
	While Index > 0
		Index -= 1
		If abAll || akFound[Members[Index]]
			Missing -= 1
		EndIf
	EndWhile
	Switch(Self, abLit && Missing < Members.Length)
	Switch(WholeMarker, abLit && Missing == 0)
EndFunction

Function Switch(ObjectReference akMarker, Bool abOn)
	If abOn
		akMarker.EnableNoWait(True)
	Else
		akMarker.DisableNoWait(True)
	EndIf
EndFunction

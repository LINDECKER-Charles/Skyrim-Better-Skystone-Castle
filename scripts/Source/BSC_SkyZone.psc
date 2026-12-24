ScriptName BSC_SkyZone Extends ObjectReference
{Bookcases of a hold in the Skyshard Arcanaeum. This marker shows the candlesticks on top of them as soon as one of its Skyshards is found; the
other one shows a large golden Skyshard between them once they all are, and the crystals of the hold turn to gold on the map. All start hidden:
BSC_SkyshardMap calls Show(), then ShowGold().}

ObjectReference Property WholeMarker Auto
Int[] Property Members Auto
{Places of its Skyshards in the lists of the map.}

; Every Skyshard of the hold is found, whatever a preview shows. Show() says so.
Bool Finished = False
; What the player was last told: 0 nothing yet, 1 the hold was not finished, 2 it is. A save made before the golden crystals starts at 0.
Int Told = 0

Function Show(Bool[] akFound, Bool abAll)
	Int Missing = Members.Length
	Int Index = Members.Length
	While Index > 0
		Index -= 1
		If akFound[Members[Index]]
			Missing -= 1
		EndIf
	EndWhile
	Finished = Missing == 0
	Switch(Self, abAll || Missing < Members.Length)
	Switch(WholeMarker, abAll || Finished)
EndFunction

; The golden crystals of the hold stand around those of the map, which stay: the player still points at them to travel. A preview shows them too, as it shows
; everything. Answers True once, when the hold was seen unfinished before: neither a map that is met finished nor a preview has any news.
Bool Function ShowGold(ObjectReference akGold, Bool abAll)
	If akGold
		Switch(akGold, abAll || Finished)
	EndIf
	Bool News = Finished && Told == 1
	If Finished
		Told = 2
	Else
		Told = 1
	EndIf
	Return News
EndFunction

Function Switch(ObjectReference akMarker, Bool abOn)
	If abOn
		akMarker.EnableNoWait(True)
	Else
		akMarker.DisableNoWait(True)
	EndIf
EndFunction

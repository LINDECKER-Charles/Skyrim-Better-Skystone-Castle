ScriptName BSC_LibraryChest Extends ObjectReference
{A container of the Great Library. A save keeps it, with what it holds, where it first met it: the linked marker is where this version of the room wants it.}

Event OnCellAttach()
	ReturnToSpot()
EndEvent

Event OnItemAdded(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akSourceContainer)
	Changed()
EndEvent

Event OnItemRemoved(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akDestContainer)
	Changed()
EndEvent

; A cabinet opens like any container: the papers are counted again, once for all that moved together.
Function Changed()
	BSC_Library Library = BSC_Library.Get()
	BSC_Works Works = BSC_Works.Get()
	If Library && Works
		Library.ForgetPapers()
		Works.CountSoon()
	EndIf
EndFunction

Function ReturnToSpot()
	ObjectReference Spot = GetLinkedRef()
	If Spot && GetDistance(Spot) > 1.0
		MoveTo(Spot)
	EndIf
EndFunction

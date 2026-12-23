ScriptName BSC_GalleryEntrance Extends BSC_LastVisit
{Where one enters the gallery of the guests. The gallery took the place of the former Collection Hall, in the same cell: whatever the player had laid on the
floors of that hall comes to the chest by the door, and so do the people who waited there.}

Float Property Reach = 8000.0 AutoReadOnly
{The whole gallery is within this distance of here, and the former hall is beyond it.}

Bool Function IsInside(ObjectReference akPiece)
	Return akPiece.GetDistance(Self) > Reach
EndFunction

Float Function Shift()
	Return 22.0
EndFunction

Function Tell()
	If Laid > 0
		Debug.Notification("What I had laid down in the former Collection Hall is by the chest, at the entrance of the gallery.")
	EndIf
EndFunction

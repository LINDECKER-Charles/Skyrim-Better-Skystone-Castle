ScriptName BSC_GalleryEntrance Extends ObjectReference
{Where one enters the gallery of the guests. The gallery took the place of the former Collection Hall, in the same cell: on the first visit, whatever the player
had laid on the floors of that hall goes into the chest by the door, and the followers who waited there come over.}

ObjectReference Property Chest Auto
{Shown once it holds something. BSC_HallMove fills it too.}
Float Property Reach = 8000.0 AutoReadOnly
{The whole gallery is within this distance of here, and the former hall is beyond it.}

Bool Done
Bool Busy

Event OnCellAttach()
	If Done || Busy || !Chest
		Return
	EndIf
	Busy = True
	Utility.Wait(1.0)
	If GetParentCell().IsAttached()
		BSC_HallMove.Gather(GetParentCell(), Chest, Self, Reach)
		Done = GetParentCell().IsAttached()
	EndIf
	Busy = False
	BSC_HallMove.Show(Chest)
EndEvent

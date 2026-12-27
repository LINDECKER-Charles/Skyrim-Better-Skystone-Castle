ScriptName BSC_PoolRacks Extends ObjectReference
{The weapon racks that stood in the bath of the Company Hall while it was dry. A save keeps them where it met them, under water now: this brings each one to its place by the wall, with the
weapon that hangs on it. The rack is the last to move of what the player uses: whatever stops this, the next visit starts again from the one that is left.}

ObjectReference[] Property Supports Auto
ObjectReference[] Property Racks Auto
{What the player activates, one per support, in the same order.}
ObjectReference[] Property Spots Auto
{Where each one stands in this version.}

; From the foot of a rack to a weapon that hangs on it. The next rack is 32 away, and what hangs there is named by its own script.
Float Property Reach = 140.0 AutoReadOnly

Event OnCellAttach()
	; The scripts of the game look at their racks on each arrival: they go first.
	RegisterForSingleUpdate(1.0)
EndEvent

Event OnUpdate()
	Int Index = 0
	While Index < Racks.Length
		If Racks[Index].GetDistance(Spots[Index]) > 1.0 && GetParentCell().IsAttached()
			Bring(Racks[Index] as WeaponRackActivateSCRIPT, Supports[Index], Spots[Index])
		EndIf
		Index += 1
	EndWhile
EndEvent

; The support tells the rack when a weapon leaves it and when one comes: the rack shows and hides by itself.
Function Bring(WeaponRackActivateSCRIPT akRack, ObjectReference akSupport, ObjectReference akSpot)
	ObjectReference Hung = akRack.PlayersDroppedWeapon
	If Hung && (Hung.GetParentCell() != GetParentCell() || Hung.GetDistance(akRack) > Reach)
		Hung = None ; taken since
	EndIf
	akSupport.MoveTo(akSpot)
	If Hung
		; A weapon hangs on a part of the model: once it is there.
		Utility.Wait(0.5)
		akRack.HandleWeaponPlacement(True)
	EndIf
	akRack.MoveTo(akSpot)
EndFunction

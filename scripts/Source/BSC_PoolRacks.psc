ScriptName BSC_PoolRacks Extends ObjectReference
{The weapon racks that stood in the bath of the Company Hall while it was dry. A save made in the hall keeps them there, under water now; in any other save they come to their place by
themselves, and only the weapon that hangs on them stays behind. This brings each one to the wall with its weapon. The rack is the last to move of what the player uses: whatever stops
this, the next visit starts again from the one that is left.}

ObjectReference[] Property Supports Auto
ObjectReference[] Property Racks Auto
{What the player activates, one per support, in the same order.}
ObjectReference[] Property Spots Auto
{Where each one stands in this version.}
ObjectReference Property Bath Auto
{The middle of where they stood.}

; From there to a weapon that hangs on the first rack or on the last one.
Float Property Reach = 200.0 AutoReadOnly

Event OnCellAttach()
	; The scripts of the game look at their racks on each arrival: they go first.
	RegisterForSingleUpdate(1.0)
EndEvent

Event OnUpdate()
	Int Index = 0
	While Index < Racks.Length
		WeaponRackActivateSCRIPT Rack = Racks[Index] as WeaponRackActivateSCRIPT
		Bool Hangs = HangsInBath(Rack.PlayersDroppedWeapon)
		If (Hangs || Rack.GetDistance(Spots[Index]) > 1.0) && GetParentCell().IsAttached()
			Bring(Rack, Supports[Index], Spots[Index], Hangs)
		EndIf
		Index += 1
	EndWhile
EndEvent

; The rack remembers a weapon that the player took since: it is with him, or elsewhere.
Bool Function HangsInBath(ObjectReference akWeapon)
	Return akWeapon && akWeapon.GetParentCell() == GetParentCell() && akWeapon.GetDistance(Bath) <= Reach
EndFunction

; The support tells the rack when a weapon leaves it and when one comes: the rack shows and hides by itself.
Function Bring(WeaponRackActivateSCRIPT akRack, ObjectReference akSupport, ObjectReference akSpot, Bool abHangs)
	akSupport.MoveTo(akSpot)
	If abHangs
		; A weapon hangs on a part of the model: once it is there.
		Utility.Wait(0.5)
		akRack.HandleWeaponPlacement(True)
	EndIf
	akRack.MoveTo(akSpot)
EndFunction

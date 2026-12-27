ScriptName BSC_CollectionSpot Extends ObjectReference
{Empty place of a collectible, shown as a glass cast of it: activating it puts the collectible the player carries on
display. The spot is enabled only while its piece is not (opposite enable parent), so the two never show together.}

Form Property Item Auto
{The collectible that belongs here.}
BSC_CollectionVault Property Vault Auto
{Storage chest of the collection.}
Message Property NotCarriedMessage Auto

; Number of times the 3D was loaded, and whether a pass of Prepare runs, and has been asked for again.
Int Loads
Bool Preparing
Bool Asked

; The marker it was last held against, and whether it was moved since the player came in.
ObjectReference Reached
Bool Returned

Event OnLoad()
	Loads += 1
	Prepare()
EndEvent

; OnLoad may not fire again when the player comes back to a cell still held in memory.
Event OnCellAttach()
	Returned = False
	Prepare()
EndEvent

; One pass at a time: two overlapping glazings can leave a cleared shape as glass. A request that comes during a pass is taken by
; that pass, which glazes again only for a 3D that it has not glazed yet: OnCellAttach can come before the 3D is there.
Function Prepare()
	Asked = True
	If Preparing
		Return
	EndIf
	Preparing = True
	Int Glazed = -1
	While Asked
		Asked = False
		BSC_Hall.Freeze(Self)
		If ReturnToSpot()
			Asked = True
		Else
			Int Load = Loads
			If Glazed != Load && BSC_Glass.Glaze(Self)
				HideShapes()
				Glazed = Load
			EndIf
		EndIf
	EndWhile
	Preparing = False
EndFunction

; A save keeps what was frozen where an earlier version had it. The linked marker, the one of its piece, is where the installed version wants both.
; True when it was moved: the game may make its 3D anew, so the next pass holds it first, before it falls, then glazes it.
; Once in a visit: one that the game would not let stand there stays where it is until the next one. The angle is only read against a
; marker that it does not know yet.
Bool Function ReturnToSpot()
	ObjectReference Spot = GetLinkedRef()
	If !Spot || Returned
		Return False
	EndIf
	Bool Away = GetDistance(Spot) > 1.0
	If !Away && Spot != Reached
		Away = BSC_Fixture.IsTurned(Self, Spot)
	EndIf
	Reached = Spot
	If Away
		Returned = True
		MoveTo(Spot)
	EndIf
	Return Away
EndFunction

; What cannot turn to glass. The list of the collection hangs on the marker of its chest, not on a property: a save made before it holds
; no value for it. The list is new to that save too, and may not have its script yet.
Function HideShapes()
	ObjectReference Marker = Vault.GetLinkedRef()
	If !Marker || !Marker.GetLinkedRef()
		Return
	EndIf
	BSC_HiddenShapes List = Marker.GetLinkedRef() as BSC_HiddenShapes
	Int Tries = 10
	While !List && Tries > 0
		Utility.Wait(0.5)
		List = Marker.GetLinkedRef() as BSC_HiddenShapes
		Tries -= 1
	EndWhile
	If List
		List.HideIn(Self)
	EndIf
EndFunction

Event OnActivate(ObjectReference akActionRef)
	Actor Player = Game.GetPlayer()
	If akActionRef == Player && !Vault.Store(Item, Player) && !BSC_Hints.Tell(Vault, Item)
		NotCarriedMessage.Show()
	EndIf
EndEvent

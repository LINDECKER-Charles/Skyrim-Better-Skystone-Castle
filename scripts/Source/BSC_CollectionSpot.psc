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

Event OnLoad()
	Loads += 1
	Prepare()
EndEvent

; OnLoad may not fire again when the player comes back to a cell still held in memory.
Event OnCellAttach()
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
		Int Load = Loads
		If Glazed != Load && BSC_Glass.Glaze(Self)
			HideShapes()
			Glazed = Load
		EndIf
	EndWhile
	Preparing = False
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
	If akActionRef == Player && !Vault.Store(Item, Player)
		NotCarriedMessage.Show()
	EndIf
EndEvent

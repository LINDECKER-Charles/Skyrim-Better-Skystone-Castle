ScriptName BSC_UniqueSpot Extends BSC_CollectionSpot
{Empty place of a unique item in the Deep Armory, shown as a glass cast of it. As in the Collection Hall, with the glass templates of this room, and an answer
of its own for an item that a quest still needs.}

Message Property NeededMessage Auto

; Number of times the 3D was loaded, and whether a pass of Prepare runs, and has been asked for again. The ones of the parent are out of reach.
Int Shown
Bool Glazing
Bool Requested

Event OnLoad()
	Shown += 1
	Prepare()
EndEvent

; BSC_UniquePlainRef and BSC_UniqueGlassRef. One pass at a time, as the parent does and for the same reason.
Function Prepare()
	Requested = True
	If Glazing
		Return
	EndIf
	Glazing = True
	Int Glazed = -1
	While Requested
		Requested = False
		BSC_Hall.Freeze(Self)
		If ReturnToSpot()
			Requested = True
		Else
			Int Load = Shown
			ObjectReference Plain = Game.GetFormFromFile(0x0F0054, BSC_Hall.PluginName()) as ObjectReference
			ObjectReference Glass = Game.GetFormFromFile(0x0F0055, BSC_Hall.PluginName()) as ObjectReference
			If Glazed != Load && BSC_Glass.GlazeWith(Self, Plain, Glass)
				HideShapes()
				Glazed = Load
			EndIf
		EndIf
	EndWhile
	Glazing = False
EndFunction

Event OnActivate(ObjectReference akActionRef)
	Actor Player = Game.GetPlayer()
	If akActionRef != Player
		Return
	EndIf
	BSC_UniqueVault Chest = Vault as BSC_UniqueVault
	Form Copy = Chest.CopyBeside(Item, Player)
	If Copy
		Message Which = Game.GetFormFromFile(0x0F04A1, BSC_Hall.PluginName()) as Message ; BSC_ReplicaChoice
		Int Chosen = Which.Show()
		If Chosen == 1 && Player.GetItemCount(Copy) > 0
			Player.RemoveItem(Copy, 1, False, Chest)
		EndIf
		If Chosen != 0
			Return
		EndIf
	EndIf
	Int Answer = Chest.Offer(Item, Player)
	If Answer == Chest.Needed
		NeededMessage.Show()
	ElseIf Answer == Chest.Missing && !BSC_Hints.Tell(Vault, Item)
		NotCarriedMessage.Show()
	EndIf
EndEvent

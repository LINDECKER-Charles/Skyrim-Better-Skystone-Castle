ScriptName BSC_LibraryBook Extends ObjectReference
{A book on its shelf in the Great Library. It has the look of the book and is not the book, which is in the chest of its part of the library.}

BSC_LibraryVault Property Vault Auto
Bool Property IsTome Auto
{A spell tome is used up by whoever opens it: it is never opened from its shelf.}
Message Property TomeMenu Auto
{Buttons, in order: take it, leave it.}
Message Property NotOwnedMessage Auto
{Shown for a book that is only previewed.}

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		Actor Player = Game.GetPlayer()
		If akActionRef != Player
			Return
		EndIf
		GoToState("Open")
		Form Record = Vault.RecordOf(Self)
		If !Record
			NotOwnedMessage.Show()
		ElseIf !IsTome
			Read(Record, Player)
		ElseIf TomeMenu.Show() == 0
			Vault.RemoveItem(Record, 1, False, Player)
		EndIf
		GoToState("Ready")
	EndEvent
EndState

State Open
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

; Opens a copy of the very book that was put there. Whoever takes that copy from the reading screen keeps it, and the one of the chest goes in its stead: nothing leaves his bag, where a quest
; may hold another copy.
Function Read(Form akRecord, Actor akPlayer)
	Int Owned = akPlayer.GetItemCount(akRecord)
	ObjectReference Copy = PlaceAtMe(akRecord)
	Copy.Activate(akPlayer)
	Utility.Wait(0.2)
	While UI.IsMenuOpen("Book Menu")
		Utility.Wait(0.2) ; some mods leave the game running behind the page
	EndWhile

	If akPlayer.GetItemCount(akRecord) > Owned
		Vault.RemoveItem(akRecord, 1, True)
	Else
		Copy.DisableNoWait()
		Copy.Delete()
	EndIf
EndFunction

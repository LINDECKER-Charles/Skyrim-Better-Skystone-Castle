ScriptName BSC_LibraryPlace Extends ObjectReference
{The empty place of a book in the Great Library: the same book in glass, see-through by its own model. It shows while its book does not.}

BSC_LibraryVault Property Vault Auto
ObjectReference Property Shelved Auto
{The book that takes its place.}
Message Property NotCarriedMessage Auto
Message Property NeededMessage Auto

Event OnActivate(ObjectReference akActionRef)
	Actor Player = Game.GetPlayer()
	If akActionRef != Player
		Return
	EndIf
	Int Answer = Vault.Offer(Shelved, Player)
	If Answer == Vault.Needed
		NeededMessage.Show()
	ElseIf Answer == Vault.Missing
		NotCarriedMessage.Show()
	EndIf
EndEvent

; ---- The lowest level of detail hides the glass. The place itself stays: its name, and what it does. There are more than six hundred places, so nothing here
; may run each time the room loads: only the state Unseen hears of it, and no place is in it unless the player chose that level.

; BSC_Glass registers every place for one when the level has changed: each looks on its own, all at once. One after the other, they would take a frame each.
Event OnUpdate()
	Follow()
EndEvent

; Safe at any time: only the level decides.
Function Follow()
	Bool Hides = BSC_Detail.HidesBooks()
	If Hides
		GoToState("Unseen")
	Else
		GoToState("")
	EndIf
	BSC_Glass.ShowBook(Self, !Hides)
EndFunction

State Unseen
	; The model is new, and shows whole: the room was loaded, or the player took the book. Kept short, for the whole room does it at once.
	Event OnLoad()
		If BSC_Detail.HidesBooks()
			BSC_Glass.ShowBook(Self, False)
		Else
			Follow()
		EndIf
	EndEvent
EndState

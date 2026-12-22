ScriptName BSC_UniqueSuit Extends ObjectReference
{Foot of a suit in the Deep Armory: places all its pieces at once, or takes them back. Each piece can also be placed and taken by itself.}

BSC_UniqueVault Property Vault Auto
FormList Property Suit Auto
{The entries of Vault.Items that make the suit.}
Message Property Menu Auto
{Buttons, in order: place what I carry, take the suit back, leave.}
Message Property NothingMessage Auto
Message Property NeededMessage Auto

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		Actor Player = Game.GetPlayer()
		If akActionRef != Player
			Return
		EndIf

		GoToState("Busy")
		Handle(Menu.Show(), Player)
		GoToState("Ready")
	EndEvent
EndState

State Busy
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

Function Handle(Int aiChoice, Actor akPlayer)
	If aiChoice == 0
		Int Stored = Vault.StoreListed(Suit, akPlayer)
		If Vault.LeftForQuests > 0
			NeededMessage.Show()
		ElseIf Stored == 0
			NothingMessage.Show()
		EndIf
	ElseIf aiChoice == 1
		Vault.ReturnListed(Suit, akPlayer)
	EndIf
EndFunction

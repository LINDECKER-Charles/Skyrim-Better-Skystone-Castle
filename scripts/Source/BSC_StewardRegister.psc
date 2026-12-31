ScriptName BSC_StewardRegister Extends ObjectReference
{Register on the counter of a section merchant: hands over the crafting materials of the section, then puts back what is left.}

BSC_SortChest Property SortChest Auto
{Knows where each material belongs.}
ObjectReference[] Property MaterialBins Auto
{Containers the merchant hands over.}
FormList Property Lent Auto
{Materials handed over and not put back yet. Empty in the plugin, filled during play.}

Int Property GoldID = 0xF AutoReadOnly Hidden

Message Property Menu Auto
{Buttons, in order: hand over the materials, put them back, leave.}
Message Property HandedMessage Auto
Message Property NothingToHandMessage Auto
Message Property ReturnedMessage Auto
Message Property NothingToReturnMessage Auto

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
		Report(HandOver(akPlayer), HandedMessage, NothingToHandMessage)
	ElseIf aiChoice == 1
		Report(PutBack(akPlayer), ReturnedMessage, NothingToReturnMessage)
	EndIf
EndFunction

Function Report(Int aiCount, Message akDone, Message akNothing)
	If aiCount > 0
		akDone.Show(aiCount)
	Else
		akNothing.Show()
	EndIf
EndFunction

Int Function HandOver(Actor akPlayer)
	Int Kinds = 0
	Int Index = 0
	While Index < MaterialBins.Length
		Kinds += Lend(MaterialBins[Index], akPlayer)
		Index += 1
	EndWhile
	Return Kinds
EndFunction

Int Function Lend(ObjectReference akBin, Actor akPlayer)
	Int Kinds = akBin.GetNumItems()
	Int Index = Kinds
	While Index > 0
		Index -= 1
		Form Material = akBin.GetNthForm(Index)
		; Gold left in a container is handed over but never taken back: the whole purse would follow it.
		If Material && Material.GetFormID() != GoldID
			Lent.AddForm(Material)
		EndIf
	EndWhile
	; Stolen materials stay stolen: handing them over does not make them clean.
	akBin.RemoveAllItems(akPlayer, True)
	Return Kinds
EndFunction

Int Function PutBack(Actor akPlayer)
	Int Returned = 0
	Int Index = Lent.GetSize()
	While Index > 0
		Index -= 1
		Returned += SortChest.Store(Lent.GetAt(Index), akPlayer)
	EndWhile
	Lent.Revert()
	Return Returned
EndFunction

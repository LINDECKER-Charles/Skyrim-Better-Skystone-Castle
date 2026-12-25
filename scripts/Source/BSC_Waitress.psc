ScriptName BSC_Waitress Extends ReferenceAlias
{A waitress of the Dining Hall. Talking to her opens a menu instead of a conversation: there are no words of hers for it.
Ordering through her is ordering from the book of the chef, so the kitchen keeps one set of rules.}

BSC_Kitchen Property Kitchen Auto
{Order book of the chef.}
Message Property Menu Auto
{Buttons, in order: order a meal, bring my plate, something to drink, leave.}
Message Property NothingServedMessage Auto
Message Property DrinkMenu Auto
{One button per drink, then one to leave.}
Potion[] Property Drinks Auto
Int[] Property DrinkPrices Auto
Message Property TooPoorMessage Auto
{Receives the price.}

; Again on every load, as the game does for its own: the block may not be kept with the save.
Event OnInit()
	BlockTalk()
EndEvent

Event OnLoad()
	BlockTalk()
EndEvent

Function BlockTalk()
	ObjectReference Who = GetReference()
	If Who
		Who.BlockActivation(True)
	EndIf
EndFunction

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Return
		EndIf

		GoToState("Busy")
		Serve(GetOwningQuest() as BSC_TableService)
		GoToState("Ready")
	EndEvent
EndState

State Busy
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

; She leaves once this is done, but before an order: the chef serves at once, and the meal on the table calls her back.
Function Serve(BSC_TableService akService)
	Int Choice = Menu.Show()
	If Choice == 0
		akService.Call(False)
		Kitchen.Activate(Game.GetPlayer())
		Return
	ElseIf Choice == 1
		BringPlate()
	ElseIf Choice == 2
		SellDrink()
	EndIf
	akService.Call(False)
EndFunction

; Wherever the player sits: the meal is the one on the table.
Function BringPlate()
	If Kitchen.Served.GetValueInt() != 1
		NothingServedMessage.Show()
	Else
		Kitchen.Eat()
	EndIf
EndFunction

Function SellDrink()
	Int Choice = DrinkMenu.Show()
	If Choice < 0 || Choice >= Drinks.Length
		Return
	EndIf
	If !BSC_Purse.Pay(DrinkPrices[Choice])
		TooPoorMessage.Show(DrinkPrices[Choice])
		Return
	EndIf
	Game.GetPlayer().AddItem(Drinks[Choice], 1)
EndFunction

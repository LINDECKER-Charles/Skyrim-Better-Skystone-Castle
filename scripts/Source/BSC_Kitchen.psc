ScriptName BSC_Kitchen Extends BSC_Service
{Order book of the chef: a dish is ordered, cooked, then served at the table of the dining hall, where the guests join in.}

Message Property Menu Auto
{One button per dish, then one to leave.}
Int[] Property Prices Auto
{What the ingredients of each dish cost.}
Potion[] Property Meals Auto
{What the player eats, in the order of the buttons.}
ObjectReference[] Property Dishes Auto
{Enable parent of what stands on the table for each dish.}
ObjectReference Property Laid Auto
{Enable parent of what lets the player eat.}
GlobalVariable Property Served Auto
{1 while the meal is on the table: the guests come and sit down.}
Float Property CookingHours = 0.5 Auto
Float Property MealHours = 3.0 Auto
Message Property TooPoorMessage Auto
{Receives the price.}
Message Property OrderedMessage Auto
Message Property ServedMessage Auto
Message Property EatenMessage Auto
Message Property AlreadyEatenMessage Auto

; Dish that was ordered, below 0 when the kitchen is idle.
Int Ordered = -1
Bool Eaten = False
; In days, like the clock of the game.
Float NextStepAt = 0.0

; The game may have missed the hour while the player was away.
Function Use()
	If Ordered >= 0 && Utility.GetCurrentGameTime() >= NextStepAt
		MoveOn()
	EndIf
	Parent.Use()
EndFunction

Bool Function Serve()
	Int Dish = Menu.Show()
	If Dish < 0 || Dish >= Meals.Length
		Return False
	EndIf
	If !BSC_Purse.Pay(Prices[Dish])
		TooPoorMessage.Show(Prices[Dish])
		Return False
	EndIf

	; Still there when the hours were slept through.
	ClearTable()
	Ordered = Dish
	OrderedMessage.Show()
	WaitFor(CookingHours)
	Return True
EndFunction

Function WaitFor(Float afHours)
	NextStepAt = Utility.GetCurrentGameTime() + afHours / 24.0
	RegisterForSingleUpdateGameTime(afHours)
EndFunction

Event OnUpdateGameTime()
	If Ordered >= 0
		MoveOn()
	EndIf
EndEvent

; First the meal is ready, then it is over.
Function MoveOn()
	If Served.GetValueInt() == 0
		LayTable()
		WaitFor(MealHours)
	Else
		ClearTable()
	EndIf
EndFunction

Function LayTable()
	Eaten = False
	Served.SetValueInt(1)
	Laid.EnableNoWait()
	Dishes[Ordered].EnableNoWait()
	ServedMessage.Show()
	Household.Reconsider()
EndFunction

Function ClearTable()
	If Ordered < 0
		Return
	EndIf
	Served.SetValueInt(0)
	Dishes[Ordered].DisableNoWait()
	Laid.DisableNoWait()
	Ordered = -1
	Household.Reconsider()
EndFunction

; Asked by the plate of the player.
Function Eat()
	If Ordered < 0
		Return
	EndIf
	If Eaten
		AlreadyEatenMessage.Show()
		Return
	EndIf
	Eaten = True
	Give(Meals[Ordered])
	EatenMessage.Show()
EndFunction

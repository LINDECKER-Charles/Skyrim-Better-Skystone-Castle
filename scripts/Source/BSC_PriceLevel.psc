ScriptName BSC_PriceLevel Hidden
{How dear the castle is: what is bought once, from a section to a banner, costs the price written on it, twice that, a half or a quarter. A taste of the
player, as the level of detail is. Nothing that was bought remembers what it cost, and nothing is ever given back: the level may change at any time.
What is paid for day after day, a meal, a lesson, a trip, keeps the price that the game gives such things. Looked up by FormID: a plugin without the record,
or a save made before it, is at the prices as they are written.}

; BSC_PriceLevel. 0: as written, which is high for most games. 1: very high. 2: low. 3: medium. One more is one step dearer, and the dearest comes back to the
; cheapest. Whatever is not a level counts as 0.
Int Function Level() Global
	GlobalVariable Setting = Game.GetFormFromFile(0x0F0360, BSC_Hall.PluginName()) as GlobalVariable
	If !Setting
		Return 0
	EndIf
	Int Value = Setting.GetValueInt()
	If Value < 0 || Value > 3
		Return 0
	EndIf
	Return Value
EndFunction

; The offers and the menu follow at once: they ask for the price each time they show it. The sign that sells the castle has to be told: call
; BSC_Castle.PriceSign() afterwards.
Function SetLevel(Int aiLevel) Global
	GlobalVariable Setting = Game.GetFormFromFile(0x0F0360, BSC_Hall.PluginName()) as GlobalVariable
	If !Setting
		Return
	EndIf
	If aiLevel < 0 || aiLevel > 3
		aiLevel = 0
	EndIf
	Setting.SetValueInt(aiLevel)
EndFunction

; What a price becomes at the level of the player: PriceAt(Level(), aiPrice), in fewer steps. A page of the menu asks for thirty prices.
Int Function Scale(Int aiPrice) Global
	GlobalVariable Setting = Game.GetFormFromFile(0x0F0360, BSC_Hall.PluginName()) as GlobalVariable
	If !Setting
		Return aiPrice
	EndIf
	Return PriceAt(Setting.GetValueInt(), aiPrice)
EndFunction

; A round number: by 5 gold below 100, by 25 below 1,000, by 50 above, the half going up. What costs something never comes for free.
Int Function PriceAt(Int aiLevel, Int aiPrice) Global
	Int Hundredths
	If aiLevel == 1
		Hundredths = aiPrice * 200
	ElseIf aiLevel == 2
		Hundredths = aiPrice * 25
	ElseIf aiLevel == 3
		Hundredths = aiPrice * 50
	Else
		Return aiPrice
	EndIf
	If aiPrice <= 0
		Return aiPrice
	EndIf
	Int Step = 50
	If Hundredths < 10000
		Step = 5
	ElseIf Hundredths < 100000
		Step = 25
	EndIf
	Int Rounded = (Hundredths + Step * 50) / (Step * 100) * Step
	If Rounded < 1
		Return 1
	EndIf
	Return Rounded
EndFunction

String Function Name(Int aiLevel) Global
	If aiLevel == 1
		Return "Very high (double)"
	ElseIf aiLevel == 2
		Return "Low (a quarter)"
	ElseIf aiLevel == 3
		Return "Medium (half)"
	EndIf
	Return "High (as made)"
EndFunction

; For the line at the foot of the menu, with the Dining Hall for an example.
String Function Describe(Int aiLevel) Global
	Return "What the castle, its sections, people and decorations cost. At this level, the Dining Hall is " + PriceAt(aiLevel, 15000) + " gold. What you have bought stays yours, and no gold is given back. Meals, lessons and trips do not change."
EndFunction

ScriptName BSC_DecorSlot Extends ObjectReference
{Part of a room that can be dressed in several styles, such as its carpets. A style that is not paid for can be tried: it is
shown until the player answers, and never outlives a visit to the room.}

BSC_Decor[] Property Styles Auto
{In the order of the buttons of Menu. The first one is free: it is how the room was built, and what it falls back to.}
ObjectReference[] Property Shown Auto
{Enable parent of the pieces of each style, in the order of Styles.}
Message Property Menu Auto
{One button per style, then one to leave.}

Int Property Chosen = 0 Auto Hidden
{Index of the style the room keeps.}

; Index of the style on trial, below 0 when there is none.
Int Tried = -1

Function Open()
	Int Style = Menu.Show()
	If Style >= Styles.Length
		Return
	EndIf

	If Styles[Style].IsOwned()
		Chosen = Style
		Apply()
	Else
		Try(Style)
	EndIf
EndFunction

Bool Function IsTrying()
	Return Tried >= 0
EndFunction

; A message box pauses the game: the style needs a moment to appear before the price is asked.
Function Try(Int aiStyle)
	Tried = aiStyle
	Display(aiStyle)
	Utility.Wait(1.5)
	Conclude()
EndFunction

Function Conclude()
	If !IsTrying()
		Return
	EndIf

	Int Style = Tried
	Int Answer = Styles[Style].Offer.Show(Styles[Style].GetPrice())
	If Answer == Styles[Style].AnswerLookAround
		Return
	EndIf
	If Answer == Styles[Style].AnswerBuy && Styles[Style].Buy()
		Chosen = Style
	EndIf
	Apply()
EndFunction

Function EndTrial()
	If IsTrying()
		Apply()
	EndIf
EndFunction

; A style that was taken back cannot stay on display.
Function Apply()
	Tried = -1
	If Chosen >= Styles.Length || !Styles[Chosen].IsOwned()
		Chosen = 0
	EndIf
	Display(Chosen)
EndFunction

Function Display(Int aiStyle)
	Int Index = Shown.Length
	While Index > 0
		Index -= 1
		If Index != aiStyle
			Shown[Index].DisableNoWait()
		EndIf
	EndWhile
	Shown[aiStyle].EnableNoWait()
EndFunction

; Reset is already a function of every reference.
Function StartOver()
	Chosen = 0
EndFunction

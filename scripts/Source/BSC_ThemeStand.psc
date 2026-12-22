ScriptName BSC_ThemeStand Extends BSC_Usable
{Ledger of a stand of the showroom: sells one element of the theme on show.}

BSC_ThemeElement Property Element Auto
Message Property AlreadyOwned Auto
Message Property ChangedMessage Auto
{The castle changes far from the stand: something has to say so.}

Function Use()
	If !Element
	ElseIf Element.IsOwned()
		AlreadyOwned.Show()
	Else
		Bool IsBought = Element.Propose()
		BSC_Showroom.Changed() ; bought or on trial, the glass of the stand gives way to the real thing
		If IsBought
			ChangedMessage.Show()
		EndIf
	EndIf
EndFunction

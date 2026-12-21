ScriptName BSC_Contract Extends BSC_Usable
{Contract on the boards of the Company Hall: hires someone, then manages them.}

BSC_Person Property Person Auto
Message Property Menu Auto
{Receives the wage. Buttons, in order: send for them, let them go, leave.}
ObjectReference Property MeetingPlace Auto
{Where the people that are sent for appear.}
Message Property AwayMessage Auto

Function Use()
	If !Person.IsOwned()
		Person.Propose()
		Return
	EndIf

	Int Choice = Menu.Show(Person.Wage)
	If Choice != 0 && Choice != 1
		Return
	EndIf
	If !Person.IsAround()
		AwayMessage.Show()
	ElseIf Choice == 0
		Person.Summon(MeetingPlace)
	Else
		Person.Dismiss()
	EndIf
EndFunction

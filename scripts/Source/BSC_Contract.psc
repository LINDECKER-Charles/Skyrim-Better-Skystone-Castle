ScriptName BSC_Contract Extends BSC_Usable
{Page on the boards of the Company Hall: hires someone, then goes. The castle accounts manage the people hired.}

BSC_Person Property Person Auto

Function Use()
	If Person.IsHired()
		; It should be gone already.
		Person.ShowPage()
	Else
		Person.Propose()
	EndIf
EndFunction

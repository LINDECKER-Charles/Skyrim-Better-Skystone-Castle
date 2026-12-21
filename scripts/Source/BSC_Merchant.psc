ScriptName BSC_Merchant Extends BSC_Purchase
{A merchant for hire. Absent from the castle until paid for.}

Actor Property Keeper Auto

Function Apply()
	Parent.Apply()

	If IsOwned()
		Keeper.EnableNoWait()
	Else
		Keeper.DisableNoWait()
	EndIf
EndFunction

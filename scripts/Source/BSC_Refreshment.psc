ScriptName BSC_Refreshment Extends BSC_Service
{A bath, or anything else that does the player good once in a while.}

Potion Property Benefit Auto
{Its effects are the ones of a potion.}
Message Property DoneMessage Auto

Bool Function Serve()
	Give(Benefit)
	DoneMessage.Show()
	Return True
EndFunction

ScriptName BSC_VipSection Extends BSC_Section
{The VIP Quarters: once built, followers can be sent there. Taken back, everyone goes home.}

BSC_VipQuarters Property House Auto

Function Apply()
	Parent.Apply()
	House.Apply(IsOwned())
EndFunction

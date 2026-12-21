ScriptName BSC_DecorStand Extends BSC_Usable
{Ledger of a stand of the showroom: sells a kind of decoration, then changes its style.}

BSC_DecorKind Property Kind Auto
Message Property ChangedMessage Auto
{The castle changes far from the stand: something has to say so.}

Function Use()
	Bool Changed
	If Kind.IsOwned()
		Changed = Kind.Choose()
	Else
		Changed = Kind.Propose()
	EndIf

	If Changed
		ChangedMessage.Show()
	EndIf
EndFunction

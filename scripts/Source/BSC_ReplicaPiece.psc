ScriptName BSC_ReplicaPiece Extends ObjectReference
{A unique item that its quest takes back, on display: says whether it is the original or a replica.}

Form Property Item Auto
{Its entry in Vault.Items.}
BSC_UniqueVault Property Vault Auto
String Property OriginalName Auto
String Property ReplicaName Auto

Event OnLoad()
	ShowName()
EndEvent

; The vault calls it too, each time the item changes.
Function ShowName()
	If Vault.ReplicaIn(Item)
		SetDisplayName(ReplicaName, True)
	Else
		SetDisplayName(OriginalName, True)
	EndIf
EndFunction

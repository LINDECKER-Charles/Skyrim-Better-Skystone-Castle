ScriptName BSC_SkyshardMap Extends ObjectReference
{Map of Skyrim on which every absorbed Skyshard lights up. Read only: it never changes anything in Skyshards.}

FormList Property Shards Auto
{Every placed Skyshard.}
FormList Property Lights Auto
{The lit crystal of each Skyshard, in the order of Shards.}
FormList Property AbsorbedShards Auto
{List in which Skyshards records the absorbed ones, in the order they are found.}
Message Property ProgressMessage Auto

Int Handled = 0

Event OnLoad()
	Refresh()
EndEvent

Event OnCellAttach()
	Refresh()
EndEvent

Event OnActivate(ObjectReference akActionRef)
	If akActionRef == Game.GetPlayer()
		ProgressMessage.Show(AbsorbedShards.GetSize(), Shards.GetSize())
		Handled = 0
		Refresh()
	EndIf
EndEvent

; Only the Skyshards absorbed since the last visit are processed. Consulting the map checks them all again.
Function Refresh()
	Int Total = AbsorbedShards.GetSize()
	If Total < Handled
		Handled = 0
	EndIf

	While Handled < Total
		Int Index = Shards.Find(AbsorbedShards.GetAt(Handled))
		If Index >= 0
			(Lights.GetAt(Index) as ObjectReference).EnableNoWait(True)
		EndIf
		Handled += 1
	EndWhile
EndFunction

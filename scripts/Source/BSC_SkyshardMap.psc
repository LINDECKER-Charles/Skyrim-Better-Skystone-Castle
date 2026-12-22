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
Bool Previewing = False

Event OnLoad()
	BSC_Hall.SignUp(Self)
	Refresh()
EndEvent

Event OnCellAttach()
	BSC_Hall.SignUp(Self)
	Refresh()
EndEvent

Event OnActivate(ObjectReference akActionRef)
	If akActionRef == Game.GetPlayer()
		ProgressMessage.Show(AbsorbedShards.GetSize(), Shards.GetSize())
		Handled = 0
		Refresh()
	EndIf
EndEvent

Function Refresh()
	If BSC_SkyRoom.IsDark(Self)
		Return
	EndIf
	Bool Preview = BSC_Hall.IsPreviewing()
	If Preview != Previewing
		Previewing = Preview
		RelightAll()
	ElseIf !Preview
		LightNewlyAbsorbed()
	EndIf
EndFunction

; Only the Skyshards absorbed since the last visit are processed. Consulting the map checks them all again.
Function LightNewlyAbsorbed()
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

Function RelightAll()
	Int Index = Shards.GetSize()
	While Index > 0
		Index -= 1
		ObjectReference Crystal = Lights.GetAt(Index) as ObjectReference
		If Previewing || AbsorbedShards.HasForm(Shards.GetAt(Index))
			Crystal.EnableNoWait(True)
		Else
			Crystal.DisableNoWait(True)
		EndIf
	EndWhile
EndFunction

; Called by the Skyshard Observatory when the player walks in, and when the room goes dark again.
Function Light(Bool abLit)
	If abLit
		Previewing = BSC_Hall.IsPreviewing()
		RelightAll()
		Handled = AbsorbedShards.GetSize()
	Else
		; The next Refresh relights everything: the preview may change while the room is dark.
		Previewing = False
		Handled = 0
		DarkenAll()
	EndIf
EndFunction

Function DarkenAll()
	Int Index = Lights.GetSize()
	While Index > 0
		Index -= 1
		(Lights.GetAt(Index) as ObjectReference).DisableNoWait(True)
	EndWhile
EndFunction

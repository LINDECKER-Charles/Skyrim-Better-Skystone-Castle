ScriptName BSC_VipPlaque Extends BSC_Usable
{Name plate of a bed in the VIP Quarters: tells whose bed it is, brings them there or ends their stay.}

BSC_VipQuarters Property House Auto
Int Property Bed Auto
{From 0.}
String Property FreeName Auto
{Shown while nobody has the bed.}
Message Property FreeMessage Auto
Message Property Menu Auto
{Names the owner of the bed. Buttons, in order: send for them, end their stay, leave.}
Message Property FollowingMessage Auto

Event OnLoad()
	ShowName()
	House.Arrive(Bed)
EndEvent

Function ShowName()
	Actor Who = House.FindOwner(Bed)
	If Who
		SetDisplayName(Who.GetDisplayName(), True)
	Else
		SetDisplayName(FreeName, True)
	EndIf
EndFunction

Function Use()
	Actor Who = House.FindOwner(Bed)
	If !Who
		FreeMessage.Show()
		Return
	EndIf

	Int Choice = Menu.Show()
	If Choice == 1
		House.Release(Bed)
	ElseIf Choice == 0 && Who.IsPlayerTeammate()
		FollowingMessage.Show()
	ElseIf Choice == 0
		Who.MoveTo(House.Spots[Bed])
	EndIf
EndFunction

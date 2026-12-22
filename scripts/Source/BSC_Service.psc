ScriptName BSC_Service Extends BSC_Usable
{Something the castle does for the player: it may need members of the staff, and some time before it can be asked again.}

BSC_Person[] Property Workers Auto
{Who does the work: all of them are needed. Left empty when it takes nobody.}
Message Property NobodyMessage Auto
{Says who has to be hired. Left empty without workers.}
Float Property RestHours = 24.0 Auto
{Game hours before it can be asked again.}
Message Property NotYetMessage Auto
{Receives the hours left. Left empty when there is nothing to wait for.}

; In days, like the clock of the game.
Float ReadyAt = 0.0

Function Use()
	If IsStaffed() && IsReady() && Serve()
		ReadyAt = Utility.GetCurrentGameTime() + RestHours / 24.0
	EndIf
EndFunction

; The player walked into it, a bath for one. Not a word when it cannot be done: they may step in and out many times.
Function Enter()
	If GetState() != "Ready"
		Return
	EndIf
	GoToState("Busy")
	If HasStaff() && ReadyAt <= Utility.GetCurrentGameTime() && Serve()
		ReadyAt = Utility.GetCurrentGameTime() + RestHours / 24.0
	EndIf
	GoToState("Ready")
EndFunction

; To be written by each service. False when nothing was done: the player can ask again at once.
Bool Function Serve()
	Return False
EndFunction

Bool Function IsStaffed()
	If HasStaff()
		Return True
	EndIf
	NobodyMessage.Show()
	Return False
EndFunction

Bool Function HasStaff()
	If !Workers
		Return True
	EndIf
	Int Index = Workers.Length
	While Index > 0
		Index -= 1
		If !Workers[Index].IsOwned()
			Return False
		EndIf
	EndWhile
	Return True
EndFunction

Bool Function IsReady()
	Float DaysLeft = ReadyAt - Utility.GetCurrentGameTime()
	If DaysLeft <= 0.0
		Return True
	EndIf
	NotYetMessage.Show(Math.Ceiling(DaysLeft * 24.0))
	Return False
EndFunction

; Effects of a potion of ours, without a word nor a trace in the inventory.
Function Give(Potion akBenefit)
	Actor Player = Game.GetPlayer()
	Player.AddItem(akBenefit, 1, True)
	Player.EquipItem(akBenefit, False, True)
EndFunction

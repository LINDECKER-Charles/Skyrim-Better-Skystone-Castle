ScriptName BSC_Works Extends Quest
{Progress of the castle: everything that can be bought, and the state that follows from it.}

BSC_Purchase[] Property Sections Auto
BSC_Purchase[] Property Merchants Auto
BSC_Household Property Household Auto
{Everyone who can be hired or invited.}
BSC_VipQuarters Property Vips Auto
{The followers who have a bed in the castle.}
ObjectReference Property FormerSwitch Auto
{Enable parent of the people of the castle before they were for hire. Its horse still follows it.}
GlobalVariable Property AllFree Auto

; BSC_WorksQuest
BSC_Works Function Get() Global
	Return Game.GetFormFromFile(0x02033E, BSC_Hall.PluginName()) as BSC_Works
EndFunction

; References of a plugin that has just been added to a save may not have their scripts yet: the first pass waits.
Event OnInit()
	ApplySoon(1.0)
EndEvent

Event OnUpdate()
	Apply()
EndEvent

; Updates only run once the game is unpaused, so a menu never waits for the whole castle.
Function ApplySoon(Float afDelay = 0.1)
	RegisterForSingleUpdate(afDelay)
EndFunction

; Asked when a game is loaded.
Function Loaded()
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.Loaded()
	EndIf
	ApplySoon(1.0)
EndFunction

Function Apply()
	ApplyAll(Sections)
	ApplyAll(Merchants)
	; The decoration themes have their own controller: a save made before it existed finds it by FormID.
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.Apply()
	EndIf

	; A quest that starts with the game does not always start in a save made before it existed.
	If !Household.IsRunning()
		Household.Start()
	EndIf
	ApplyAll(Household.Staff)
	ApplyTableService()
	Household.ApplyRooms()
	BringBackHorse()
EndFunction

; Its waitresses again: the household of a save made before them does not list the new one.
Function ApplyTableService()
	BSC_TableService Service = BSC_TableService.Get()
	If !Service
		Return
	EndIf
	If !Service.IsRunning()
		Service.Start()
	EndIf
	ApplyAll(Service.Staff)
EndFunction

; The switch that could turn it off in an earlier save is gone.
Function BringBackHorse()
	If FormerSwitch && FormerSwitch.IsDisabled()
		FormerSwitch.EnableNoWait()
	EndIf
EndFunction

Function ApplyAll(BSC_Purchase[] akPurchases)
	Int Index = akPurchases.Length
	While Index > 0
		Index -= 1
		akPurchases[Index].Apply()
	EndWhile
EndFunction

Function BuildAll()
	SetAllOwned(True)
	ApplySoon()
EndFunction

; Reset is already a function of every quest.
Function StartOver()
	SetAllOwned(False)
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.StartOver()
	EndIf
	Household.StartOver()
	ApplySoon()
EndFunction

Function SetAllOwned(Bool abOwned)
	SetOwned(Sections, abOwned)
	SetOwned(Merchants, abOwned)
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.SetAllOwned(abOwned)
	EndIf
	SetOwned(Household.Staff, abOwned)
	BSC_TableService Service = BSC_TableService.Get()
	If Service
		SetOwned(Service.Staff, abOwned)
	EndIf
EndFunction

; What is taken back also forgets what the player chose for it.
Function SetOwned(BSC_Purchase[] akPurchases, Bool abOwned)
	Household.Settle()
	Int Index = akPurchases.Length
	While Index > 0
		Index -= 1
		If abOwned
			akPurchases[Index].SetOwned(True)
		Else
			akPurchases[Index].StartOver()
		EndIf
	EndWhile
EndFunction

ScriptName BSC_ConfigMenu Extends SKI_ConfigBase
{Mod configuration menu. It needs SkyUI: without it this script does not load and the hall works as usual.}

GlobalVariable Property PreviewAll Auto
{1 while every piece of the hall is shown, whether the player owns it or not.}
FormList Property Exhibits Auto
{Chests and maps of the installed patches. They sign up when the player enters the hall.}

Int PreviewOption = -1

Event OnConfigInit()
	ModName = "Better Skystone Castle"
EndEvent

Event OnPageReset(String a_page)
	AddHeaderOption("Developer")
	PreviewOption = AddToggleOption("Fill the Collection Hall", IsPreviewing())
EndEvent

Event OnOptionHighlight(Int a_option)
	If a_option == PreviewOption
		SetInfoText("Shows every piece of every collection and lights the whole Skyshard map, owned or not. You receive nothing, and switching it off brings back your real collection. Applied when the menu closes.")
	EndIf
EndEvent

Event OnOptionSelect(Int a_option)
	If a_option == PreviewOption
		SetPreview(!IsPreviewing())
	EndIf
EndEvent

Event OnOptionDefault(Int a_option)
	If a_option == PreviewOption
		SetPreview(False)
	EndIf
EndEvent

; Updates only run once the game is unpaused, so the menu never waits for hundreds of references.
Event OnUpdate()
	Int Index = Exhibits.GetSize()
	While Index > 0
		Index -= 1
		RefreshExhibit(Exhibits.GetAt(Index))
	EndWhile
EndEvent

Bool Function IsPreviewing()
	Return PreviewAll.GetValueInt() == 1
EndFunction

Function SetPreview(Bool abPreview)
	PreviewAll.SetValueInt(abPreview as Int)
	SetToggleOptionValue(PreviewOption, abPreview)
	RegisterForSingleUpdate(0.1)
EndFunction

; The entry of an uninstalled patch is None: both casts fail and it is skipped.
Function RefreshExhibit(Form akExhibit)
	BSC_CollectionVault Vault = akExhibit as BSC_CollectionVault
	If Vault
		Vault.Refresh()
		Return
	EndIf

	BSC_SkyshardMap ShardMap = akExhibit as BSC_SkyshardMap
	If ShardMap
		ShardMap.Refresh()
	EndIf
EndFunction

ScriptName BSC_Uniques Extends Quest
{The unique items of the Deep Armory as a whole: how many are there, and the preview that fills every place, an option of the menu. Everything is looked up by
FormID: callers test for None, in a plugin without the collection.}

; Neither relies on an initial value.
Bool Asked ; the menu asked for a change that is not made yet
Bool Wanted

; BSC_UniquesQuest
BSC_Uniques Function Get() Global
	Return Game.GetFormFromFile(0x0F0050, BSC_Hall.PluginName()) as BSC_Uniques
EndFunction

; BSC_UniqueVaults: the chests.
FormList Function Vaults() Global
	Return Game.GetFormFromFile(0x0F0051, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_UniqueSections: the registers of the sections, as one walks down.
FormList Function Sections() Global
	Return Game.GetFormFromFile(0x0F03B0, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_UniquePreview: 1 while every place shows its piece.
GlobalVariable Function Preview() Global
	Return Game.GetFormFromFile(0x0F0052, BSC_Hall.PluginName()) as GlobalVariable
EndFunction

Bool Function IsPreviewing() Global
	GlobalVariable All = Preview()
	Return All && All.GetValueInt() == 1
EndFunction

; A list made of groups: a FormList, then the forms that belong to it. Answers the list that a form belongs to, or None. No form is there twice: a list with a
; form twice is not known to load as it was written.
FormList Function GroupOf(FormList akGroups, Form akForm) Global
	Int Index = akGroups.Find(akForm)
	While Index > 0
		Index -= 1
		FormList Group = akGroups.GetAt(Index) as FormList
		If Group
			Return Group
		EndIf
	EndWhile
	Return None
EndFunction

; ---- The count

Int Function CountHeld()
	Return Count(True)
EndFunction

Int Function CountTotal()
	Return Count(False)
EndFunction

Int Function Count(Bool abHeld)
	FormList All = Vaults()
	Int Sum = 0
	Int Index = All.GetSize()
	While Index > 0
		Index -= 1
		BSC_UniqueVault Vault = All.GetAt(Index) as BSC_UniqueVault
		If Vault
			If abHeld
				Sum += Vault.CountHeld()
			Else
				Sum += Vault.CountTotal()
			EndIf
		EndIf
	EndWhile
	Return Sum
EndFunction

; ---- The preview

Bool Function IsBuilt()
	BSC_DeepArmory Armory = BSC_DeepArmory.Get()
	Return Armory && Armory.IsOwned() && Vaults().GetSize() > 0
EndFunction

Bool Function IsWaiting()
	Return Asked
EndFunction

; What the player asked for last.
Bool Function IsOn()
	If Asked
		Return Wanted
	EndIf
	Return IsPreviewing()
EndFunction

; Updates only run once the game is unpaused: the menu never waits for the room.
Function Ask(Bool abShown)
	Wanted = abShown
	Asked = True
	If !IsRunning()
		Start() ; a quest that starts with the game does not always start in a save made before it existed
	EndIf
	RegisterForSingleUpdate(0.1)
EndFunction

; For whoever hears that a game was loaded: whatever became of the last update, what was asked is done.
Function Loaded()
	If Asked
		RegisterForSingleUpdate(1.0)
	EndIf
EndFunction

Event OnUpdate()
	If !Asked
		Return
	EndIf
	Asked = False
	Preview().SetValueInt(Wanted as Int)
	FormList All = Vaults()
	Int Steps = 0
	Bool Near = False
	Int Index = All.GetSize()
	While Index > 0
		Index -= 1
		BSC_UniqueVault Vault = All.GetAt(Index) as BSC_UniqueVault
		If Vault
			Steps += Vault.CountChanges()
			Near = Near || Vault.Is3DLoaded()
		EndIf
	EndWhile

	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Begin("Deep Armory", Steps, Near)
	EndIf
	Index = All.GetSize()
	While Index > 0
		Index -= 1
		BSC_UniqueVault Vault = All.GetAt(Index) as BSC_UniqueVault
		If Vault
			Vault.RefreshFor(Sign)
		EndIf
	EndWhile
	If Sign
		Sign.Finish()
	EndIf
EndEvent

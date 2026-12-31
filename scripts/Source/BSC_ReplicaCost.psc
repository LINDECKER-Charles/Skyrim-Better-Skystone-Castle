ScriptName BSC_ReplicaCost Hidden
{What a replica of the Replica Workbench, in the Deep Armory, costs: a taste of the player, chosen in the configuration menu. Each replica has a recipe for each choice, and
this global shows one of them: the bench follows at once, and nothing is done when a save loads. Looked up by FormID: a plugin without the record, or a save made before
it, asks for the materials.}

; BSC_ReplicaCost. 0: the materials that the recipe names. 1: nothing. 2: as much gold as those materials are worth. None in a plugin that does not have it.
GlobalVariable Function Setting() Global
	Return Game.GetFormFromFile(0x0F0203, BSC_Hall.PluginName()) as GlobalVariable
EndFunction

; Whatever is not a choice counts as 0.
Int Function Choice() Global
	GlobalVariable Cost = Setting()
	If !Cost
		Return 0
	EndIf
	Int Value = Cost.GetValueInt()
	If Value < 0 || Value > 2
		Return 0
	EndIf
	Return Value
EndFunction

Function SetChoice(Int aiChoice) Global
	GlobalVariable Cost = Setting()
	If !Cost
		Return
	EndIf
	If aiChoice < 0 || aiChoice > 2
		aiChoice = 0
	EndIf
	Cost.SetValueInt(aiChoice)
EndFunction

String Function Name(Int aiChoice) Global
	If aiChoice == 1
		Return "Free"
	ElseIf aiChoice == 2
		Return "Gold"
	EndIf
	Return "Materials"
EndFunction

; For the line at the foot of the menu.
String Function Describe(Int aiChoice) Global
	If aiChoice == 1
		Return "The Replica Workbench of the Deep Armory makes a replica out of nothing: no materials, no gold. The bench follows at once."
	ElseIf aiChoice == 2
		Return "The Replica Workbench of the Deep Armory takes gold instead of materials, as much as they are worth: nothing to carry. The bench follows at once."
	EndIf
	Return "The Replica Workbench of the Deep Armory takes the materials that each recipe names. Free and Gold need none. The bench follows at once."
EndFunction

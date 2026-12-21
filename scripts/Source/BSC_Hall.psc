ScriptName BSC_Hall Hidden
{State shared by every exhibit of the Collection Hall. It is looked up by FormID instead of being a property, so chests
and maps already stored in a save find it too.}

String Function PluginName() Global
	Return "BetterSkystoneCastle.esp"
EndFunction

; BSC_PreviewAll
Bool Function IsPreviewing() Global
	GlobalVariable PreviewAll = Game.GetFormFromFile(0x000862, PluginName()) as GlobalVariable
	Return PreviewAll && PreviewAll.GetValueInt() == 1
EndFunction

; BSC_Exhibits
Function SignUp(ObjectReference akExhibit) Global
	FormList Exhibits = Game.GetFormFromFile(0x000863, PluginName()) as FormList
	If Exhibits && !Exhibits.HasForm(akExhibit)
		Exhibits.AddForm(akExhibit)
	EndIf
EndFunction

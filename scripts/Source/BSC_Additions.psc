ScriptName BSC_Additions Hidden
{Records that came after the first saves, looked up by FormID: the properties of a script that a save already holds keep their old content.
Both may be None, in a plugin that does not have them.}

; BSC_LaterPurchases: sections that are not in BSC_Works.Sections.
FormList Function LaterPurchases() Global
	Return Game.GetFormFromFile(0x0F000B, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_BathUndress: 1 while people, the player included, undress in the baths.
GlobalVariable Function BathUndress() Global
	Return Game.GetFormFromFile(0x0F000A, BSC_Hall.PluginName()) as GlobalVariable
EndFunction

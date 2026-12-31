ScriptName BSC_Additions Hidden
{Records that came after the first saves, looked up by FormID: the properties of a script that a save already holds keep their old content.
Each may be None, in a plugin that does not have them.}

; BSC_LaterPurchases: sections that are not in BSC_Works.Sections.
FormList Function LaterPurchases() Global
	Return Game.GetFormFromFile(0x0F000B, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_LaterMerchants: merchants for hire that are not in BSC_Works.Merchants. The fence came with 1.1.0.
FormList Function LaterMerchants() Global
	Return Game.GetFormFromFile(0x0F000C, BSC_Hall.PluginName()) as FormList
EndFunction

; BSC_BathUndress: 1 when the player wants to undress in the baths of the Dining Hall and of the Company Hall. The other people do not depend on it.
GlobalVariable Function BathUndress() Global
	Return Game.GetFormFromFile(0x0F000A, BSC_Hall.PluginName()) as GlobalVariable
EndFunction

; BSC_DevMenu: 1 when the configuration menu also shows the pages of the developer, 0 for everyone else.
GlobalVariable Function DevMenu() Global
	Return Game.GetFormFromFile(0x0F00A0, BSC_Hall.PluginName()) as GlobalVariable
EndFunction

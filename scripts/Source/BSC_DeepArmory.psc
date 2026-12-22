ScriptName BSC_DeepArmory Extends BSC_Section
{The Deep Armory. A section added after the first saves: BSC_Works.Sections does not hold it, BSC_LaterPurchases does.}

; None in a plugin that does not have it yet.
BSC_DeepArmory Function Get() Global
	Return Game.GetFormFromFile(0x0F0005, BSC_Hall.PluginName()) as BSC_DeepArmory
EndFunction

ScriptName BSC_CellLight Hidden
{Gives a room another lighting template, through powerofthree's Papyrus Extender. Apart from everything else, because it names a type that only
exists with that mod: without it, the game cannot load this script, and nothing calls it.}

; Ask BSC_Glass.IsSupported() first.
Function Set(Cell akRoom, Form akTemplate) Global
	LightingTemplate Template = akTemplate as LightingTemplate
	If Template
		PO3_SKSEFunctions.SetLightingTemplate(akRoom, Template)
	EndIf
EndFunction

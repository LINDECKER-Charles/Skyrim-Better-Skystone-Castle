ScriptName SKI_ConfigBase Extends Quest Hidden
{Compile-time declaration of the SkyUI members used by BSC_ConfigMenu. Written for this repository, never compiled to a
.pex nor shipped: in game the real script comes from SkyUI. It keeps SkyUI and SKSE sources out of the build.}

String Property ModName Auto

Event OnConfigInit()
EndEvent

Event OnConfigClose()
EndEvent

Event OnPageReset(String a_page)
EndEvent

Event OnOptionSelect(Int a_option)
EndEvent

Event OnOptionDefault(Int a_option)
EndEvent

Event OnOptionHighlight(Int a_option)
EndEvent

Int Function AddHeaderOption(String a_text, Int a_flags = 0)
EndFunction

Int Function AddToggleOption(String a_text, Bool a_checked, Int a_flags = 0)
EndFunction

Function SetToggleOptionValue(Int a_option, Bool a_checked, Bool a_noUpdate = False)
EndFunction

Function SetCursorFillMode(Int a_fillMode)
EndFunction

Function SetInfoText(String a_text)
EndFunction

ScriptName SKI_ConfigBase Extends Quest Hidden
{Compile-time declaration of the SkyUI members used by BSC_ConfigMenu and its pages. Written for this repository, never compiled to a
.pex nor shipped: in game the real script comes from SkyUI. It keeps SkyUI and SKSE sources out of the build.}

String Property ModName Auto
String[] Property Pages Auto

Int Property TOP_TO_BOTTOM = 2 AutoReadOnly
Int Property OPTION_FLAG_DISABLED = 1 AutoReadOnly

Int Function GetVersion()
EndFunction

Event OnVersionUpdate(Int a_version)
EndEvent

Event OnConfigInit()
EndEvent

Event OnConfigOpen()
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

Int Function AddTextOption(String a_text, String a_value, Int a_flags = 0)
EndFunction

Int Function AddEmptyOption()
EndFunction

Function SetToggleOptionValue(Int a_option, Bool a_checked, Bool a_noUpdate = False)
EndFunction

Function SetTextOptionValue(Int a_option, String a_value, Bool a_noUpdate = False)
EndFunction

Function SetCursorFillMode(Int a_fillMode)
EndFunction

Function SetCursorPosition(Int a_position)
EndFunction

Function ForcePageReset()
EndFunction

Bool Function ShowMessage(String a_message, Bool a_withCancel = True, String a_acceptLabel = "$Accept", String a_cancelLabel = "$Cancel")
EndFunction

Function SetInfoText(String a_text)
EndFunction

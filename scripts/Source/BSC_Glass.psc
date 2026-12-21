ScriptName BSC_Glass Hidden
{Turns the empty places of the Collection Hall into glass. A texture set cannot do it: opacity belongs to the material of a
mesh, and these meshes are other mods'. powerofthree's Papyrus Extender can copy the material of another reference; without
it, the places keep their opaque texture. Kept apart from BSC_Hall, so that nothing else depends on that mod.}

Bool Function IsSupported() Global
	Return SKSE.GetPluginVersion("powerofthree's Papyrus Extender") > 0
EndFunction

; BSC_PlainTemplateRef, BSC_GlassTemplateRef, BSC_CastStone
Function Glaze(ObjectReference akSpot) Global
	If !IsSupported()
		Return
	EndIf
	ObjectReference Plain = Game.GetFormFromFile(0x000F03, BSC_Hall.PluginName()) as ObjectReference
	ObjectReference Glass = Game.GetFormFromFile(0x000F04, BSC_Hall.PluginName()) as ObjectReference
	TextureSet Stone = Game.GetFormFromFile(0x000897, BSC_Hall.PluginName()) as TextureSet
	If !Plain || !Glass || !Stone
		Return
	EndIf

	; The templates load with the room, not always before its places.
	Int Tries = 20
	While Tries > 0 && akSpot.Is3DLoaded() && !(Plain.Is3DLoaded() && Glass.Is3DLoaded())
		Utility.Wait(0.5)
		Tries -= 1
	EndWhile

	; Only the shapes that wear our stone change: those hidden or already made of glass keep their look.
	String Worn = Stone.GetNthTexturePath(0)
	If Worn != "" && akSpot.Is3DLoaded() && Plain.Is3DLoaded() && Glass.Is3DLoaded()
		; A shape that already has the shader type of the template is skipped, so all of them become plain (0) before they
		; become glass (1). Texture 8 is unused: it is the one kept from the place, all the others come from the template.
		PO3_SKSEFunctions.SetShaderType(akSpot, Plain, Worn, 0, 8, False, False)
		PO3_SKSEFunctions.SetShaderType(akSpot, Glass, Worn, 1, 8, False, False)
	EndIf
EndFunction

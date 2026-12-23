ScriptName PO3_SKSEFunctions Hidden
{Compile-time declaration of the functions of powerofthree's Papyrus Extender used by BSC_Glass, BSC_CellLight and BSC_QuestItems. Written for this
repository, never compiled to a .pex nor shipped: in game the real script comes from that mod.}

Function SetShaderType(ObjectReference akRef, ObjectReference akTemplate, String asDiffusePath, Int aiShaderType, Int aiTextureType, Bool abNoWeapons, Bool abNoAlphaProperty) Global Native

Function ToggleChildNode(ObjectReference akRef, String asNodeName, Bool abDisable) Global Native

Function SetLightingTemplate(Cell akCell, LightingTemplate akLightingTemplate) Global Native

Form[] Function GetQuestItems(ObjectReference akRef, Bool abNoEquipped = False, Bool abNoFavorited = False) Global Native

ObjectReference[] Function FindAllReferencesOfFormType(ObjectReference akRef, Int formType, Float afRadius) Global Native

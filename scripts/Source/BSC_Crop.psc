ScriptName BSC_Crop Extends ObjectReference
{Something that grows in the beds of the Terraced Gardens. A crop is a reference in a list, so a later version can add one: a save keeps the
properties of the gardens as they were.}

Form Property Item Auto
{What it gives.}
Int Property Yield Auto
{How many of them the gardener brings in from a bed, each day.}
Form Property Plant Auto
{What stood in the beds of the first version, which a save may still hold. The plant that grows now is in the list BSC_GardenFlora.}
Float Property Size = 1.0 Auto
{Scale of each plant.}

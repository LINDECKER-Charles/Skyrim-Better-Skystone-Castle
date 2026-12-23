ScriptName BSC_Crop Extends ObjectReference
{Something that grows in the beds of the Terraced Gardens. A crop is a reference in a list, so a later version can add one: a save keeps the
properties of the gardens as they were.}

Form Property Item Auto
{What it gives.}
Int Property Yield Auto
{How many of them a bed gives in a day.}
Form Property Plant Auto
{What stands in the bed. Its script is BSC_GardenPlant.}
Float Property Size = 1.0 Auto
{Scale of each plant.}

public static class OfflinePlanetSaveReader
{
    public static bool TryRead(SaveSystem saveSystem, OfflinePlanetEntry entry,
        out GameDataSave save, out string error)
    {
        save = default;
        error = "SaveSystem is missing.";
        if (saveSystem == null)
            return false;

        PlanetSaveCompatibility.Status status = saveSystem.ReadCompatiblePlanetSnapshot(
            entry, out save, out _, out error);
        return status == PlanetSaveCompatibility.Status.Valid ||
               status == PlanetSaveCompatibility.Status.Adapted;
    }

    public static bool TryRead(SaveSystem saveSystem, OfflinePlanetEntry entry, out GameDataSave save,
        out SaveSystem.SaveSource source, out string rawJson, out string error)
    {
        if (saveSystem == null)
        {
            save = default;
            source = null;
            rawJson = null;
            error = "SaveSystem is missing.";
            return false;
        }
        return saveSystem.TryReadClosedPlanet(entry, out save, out source, out rawJson, out error);
    }
}

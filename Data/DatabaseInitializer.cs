namespace TravelAgency.Data;

public static class DatabaseInitializer
{
    public static void Initialize(AgencyDatabase database)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction();
        if (AgencyDatabase.Scalar(db, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='employees'", tx) == 0)
        {
            using var stream = typeof(DatabaseInitializer).Assembly.GetManifestResourceStream("TravelAgency.Schema.sql")!;
            using var reader = new StreamReader(stream);
            AgencyDatabase.Execute(db, reader.ReadToEnd(), tx);
        }
        if (AgencyDatabase.Scalar(db, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='tours'", tx) == 0)
        {
            using var stream = typeof(DatabaseInitializer).Assembly.GetManifestResourceStream("Agency.sql")!;
            using var reader = new StreamReader(stream);
            AgencyDatabase.Execute(db, reader.ReadToEnd(), tx);
        }
        tx.Commit();
    }
}

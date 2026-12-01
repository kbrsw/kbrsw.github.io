namespace migration.Models;

public enum SourceType
{
    Continuous,
    Pulse,
    Finite
}

public class MigrationInput
{
    public double DistanceM { get; set; } = 100;
    public double InitialConcentration { get; set; } = 100;
    public double HalfLifeYears { get; set; } = 30;
    public double Kd { get; set; } = 0.1;
    public double HydraulicConductivity { get; set; } = 1;
    public double HydraulicConductivityErrorPercent { get; set; } = 20;
    public double ConcentrationErrorPercent { get; set; } = 20;
    public double Gradient { get; set; } = 0.01;
    public double GradientErrorPercent { get; set; } = 15;
    public double Porosity { get; set; } = 0.3;
    public double PorosityErrorPercent { get; set; } = 10;
    public double BulkDensity { get; set; } = 1600;
    public double BulkDensityErrorPercent { get; set; } = 5;
    public double LongitudinalDispersion { get; set; } = 5;
    public double DispersionErrorPercent { get; set; } = 30;
    public SourceType SourceType { get; set; } = SourceType.Continuous;
    public double SourceDurationDays { get; set; } = 365;
}
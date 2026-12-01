namespace EngineeringCenter.Application.Enums;

public enum ClientKind
{
    Contract = 0,      // linked hospital with a contract
    PerCall = 1,       // linked hospital, paid per call
    OffPlatform = 2    // a client that does not use the platform
}

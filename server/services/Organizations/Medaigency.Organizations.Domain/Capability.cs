namespace Medaigency.Organizations.Domain;

/// <summary>Service catalogue (FR-ADMIN-08): what an organisation can do for an incident.</summary>
public enum Capability
{
    MedicalEmergency,
    AmbulanceTransport,
    HospitalBeds,
    Blood,
    FireAndRescue,
    RoadAndPolice,
    Shelter,
    Food,
    Water,
    AnimalRescue,
    DebrisClearing,
    PrimaryCare,
    PsychosocialSupport,
    NonFoodItems,
    MedicinesAndSupplies,
    Evacuation,
    ExplosiveOrdnance,
}

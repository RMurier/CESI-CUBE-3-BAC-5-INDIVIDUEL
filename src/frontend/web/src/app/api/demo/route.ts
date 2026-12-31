import { NextResponse } from "next/server";

// Lu à chaque requête : la même image sert tous les environnements, seule la variable change.
export const dynamic = "force-dynamic";

/** Dit au back-office s'il peut proposer de créer des données de démonstration, et de tout effacer. */
export function GET(): NextResponse<{ enabled: boolean; resetEnabled: boolean }> {
  return NextResponse.json({
    enabled: process.env.DEMO_DATA_ENABLED === "true",
    resetEnabled: process.env.DataReset__Enabled === "true",
  });
}

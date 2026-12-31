# ChemLabSim V3 — Physical audio event map

Audio is tied to a real action or audible physical process. It is not added to every visual change: precipitation, crystallisation, ordinary evaporation and condensation are generally silent in a classroom laboratory unless accompanied by bubbling, escaping vapour, or glassware contact.

| Event | Audio behaviour | Trigger |
|---|---|---|
| Mix action | Short recorded glassware handling/clink | Mix button confirmation |
| Pour | Recorded liquid pour one-shot | Reagent stream starts |
| Stirring | Recorded spoon-in-glass loop | Stir intensity is active during the reaction |
| Grinding | Recorded hand-grinder one-shot, rate-limited | Student meaningfully changes grinding intensity |
| Effervescence | Recorded fizz cue | Gas-producing aqueous reaction |
| Gas / vapour release | Soft gas-release loop | Gas or vapour is visibly escaping |
| Simmering | Low bubbling loop | Liquid is below/near its boiling point |
| Boiling | Strong boiling loop | Liquid reaches its boiling point |
| Heating on/off | Short switch clicks | Heater state changes |
| Ignition | Recorded ignition one-shot | Flame starts |
| Combustion | Recorded fire loop | Flame remains active |
| Overpressure rupture | Explosion one-shot plus particle burst and lid release | Sealed simulation vessel exceeds its pressure limit |

The pressure-vessel control is explicitly marked **simulation only**. The normal vessel remains open and vented by default. The sealed mode exists to demonstrate pressure accumulation and rupture; it is not an instruction to seal real laboratory glassware.

`LabSizzle` is an available CC0 source asset, but is intentionally not played for ordinary boiling or evaporation: those are not the same event as quenching hot metal in liquid. It should only be connected to a future explicit quench interaction.

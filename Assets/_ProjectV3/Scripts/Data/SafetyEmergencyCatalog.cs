// ChemLabSim V3 — evidence-based emergency reference scenarios.
// Educational guidance only. Always follow the chemical-specific SDS and local emergency procedures.

namespace ChemLabSimV3.Data
{
    public sealed class SafetyScenario
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string Symptoms;
        public readonly string ImmediateActions;
        public readonly string Avoid;
        public readonly string Escalation;
        public readonly string Sources;

        public SafetyScenario(string id, string title, string symptoms, string immediateActions,
                              string avoid, string escalation, string sources)
        {
            Id = id; Title = title; Symptoms = symptoms; ImmediateActions = immediateActions;
            Avoid = avoid; Escalation = escalation; Sources = sources;
        }
    }

    public static class SafetyEmergencyCatalog
    {
        public static readonly SafetyScenario[] All =
        {
            new SafetyScenario("eye_chemical", "Chemical in the eyes",
                "Pain, redness, tearing, blurred vision or light sensitivity.",
                "Start eyewash immediately. Flush gently with copious clean running water; hold eyelids open and remove contact lenses if easy to do. Continue for at least 15 minutes unless the product SDS or emergency professionals specify otherwise. Arrange urgent medical assessment and take the product label/SDS.",
                "Do not rub the eye, neutralise the chemical with another chemical, or delay irrigation while searching for the SDS.",
                "Urgent medical assessment for every significant chemical eye exposure; emergency care immediately for corrosives, severe pain or vision changes.",
                "AHA/Red Cross 2024 First Aid Guidelines; CDC/NIOSH First Aid Procedures"),

            new SafetyScenario("skin_chemical", "Chemical on the skin",
                "Burning, pain, redness, whitening, blistering or skin irritation; some effects may be delayed.",
                "Protect the rescuer. Remove contaminated clothing and jewellery while avoiding secondary exposure. For most liquids, rinse skin promptly with abundant running water. Gently brush off dry powder first when safe. Check the exact SDS Section 4 because some substances require specific decontamination.",
                "Do not rub the skin or attempt chemical neutralisation. Do not touch contaminated clothing with bare hands. Do not apply creams or home remedies.",
                "Urgent medical assessment for corrosives, large areas, persistent symptoms, systemic symptoms or uncertain substances.",
                "CDC Chemical Emergencies; CDC/NIOSH; AHA/Red Cross 2024"),

            new SafetyScenario("inhalation", "Inhaled vapour, gas or dust",
                "Cough, throat irritation, headache, dizziness, nausea, wheezing, breathlessness or confusion.",
                "Do not enter a contaminated area without appropriate training and respiratory protection. Move the person to fresh air only if it is safe to do so. Keep them at rest and call local emergency services for breathing difficulty, collapse or significant exposure. Provide the product name/SDS to responders.",
                "Do not attempt an unprotected rescue into a fume-filled room. Do not give food, drink or medication to an unconscious person.",
                "Emergency response for breathing difficulty, chest pain, confusion, collapse or suspected toxic gas exposure; symptoms can be delayed.",
                "CDC Chemical Emergencies; CDC/NIOSH First Aid Procedures"),

            new SafetyScenario("ingestion", "Chemical swallowed",
                "Mouth/throat burns, drooling, vomiting, abdominal pain, coughing, drowsiness or no immediate symptoms.",
                "Call local emergency services or a poison information service immediately and identify the exact product, amount and time. Keep the container or SDS available. Follow professional instructions.",
                "Do NOT induce vomiting. Do NOT give food, drink, milk or attempt neutralisation unless poison specialists specifically instruct you.",
                "Treat corrosive, toxic, unknown or symptomatic ingestion as an emergency. Never wait for symptoms before seeking expert advice.",
                "CDC Chemical Emergencies; CDC/NIOSH; Poison Control First Aid"),

            new SafetyScenario("thermal_burn", "Thermal burn or scald",
                "Pain, redness, swelling, blisters, peeling, white or charred skin. Severe burns may be less painful.",
                "Stop the burning process without endangering yourself. Cool the affected area under cool running water for 20 minutes. Remove nearby jewellery and loose clothing, but not anything stuck to the skin. Keep the rest of the person warm and cover loosely with a clean non-fluffy dressing.",
                "Do not use ice, iced water, butter, oils, toothpaste or creams. Do not burst blisters or pull off stuck material.",
                "Emergency assessment for deep or large burns, face/hands/feet/genitals, circumferential burns, inhalation injury, or any electrical/chemical burn.",
                "WHO Burns Fact Sheet; NHS Burns and Scalds"),

            new SafetyScenario("chemical_burn", "Chemical burn",
                "Pain, redness, discolouration, blistering or tissue damage; severity may progress after contact.",
                "Protect yourself from contamination. Remove contaminated clothing. For most liquid chemical burns, irrigate immediately with copious running water; brush dry material away first when appropriate. Follow the exact SDS Section 4 and seek urgent medical care.",
                "Do not touch the chemical bare-handed, rub the area, apply creams, or try to neutralise acids with alkalis (or vice versa). Some substances react dangerously with water: follow substance-specific emergency instructions.",
                "Chemical burns require urgent professional assessment, especially corrosives, large areas, eyes, face, hands or genital areas.",
                "WHO Burns Fact Sheet; CDC Chemical Emergencies; product SDS"),

            new SafetyScenario("uv_eye", "UV / intense light exposure to eyes",
                "Photokeratitis may cause delayed gritty or sandy sensation, severe eye pain, tearing, redness, light sensitivity and blurred vision.",
                "Stop exposure and move to a darkened area. Remove contact lenses. Do not rub the eyes; a cool clean compress over closed eyelids may ease discomfort. Arrange prompt eye-care assessment, especially after an industrial UV source or welding/bright-flame exposure.",
                "Never look directly at UV lamps, welding arcs or a burning magnesium source. Do not use anaesthetic eye drops or leftover prescription drops.",
                "Urgent eye assessment for pain, photophobia or vision changes. Symptoms may appear hours after exposure.",
                "FDA Ultraviolet Radiation; American Academy of Ophthalmology Photokeratitis"),

            new SafetyScenario("heat_exhaustion", "Heat exhaustion",
                "Heavy sweating, headache, nausea, dizziness, weakness, thirst, irritability and reduced urine output.",
                "Stop activity and move to a cool or shaded place. Remove unnecessary clothing, cool the person with wet cloths/cool water and airflow. If fully alert and able to swallow, offer frequent small sips of cool water. Have someone stay with them and obtain medical assessment.",
                "Do not leave the person alone or send them back into the hot environment. Do not give fluids to anyone confused, vomiting repeatedly or unable to swallow safely.",
                "Seek medical evaluation. Call emergency services if symptoms worsen, vomiting prevents drinking, or heat stroke is suspected.",
                "CDC/NIOSH Heat-related Illnesses"),

            new SafetyScenario("heat_stroke", "Heat stroke — life-threatening emergency",
                "Confusion, altered behaviour, slurred speech, collapse, seizure or very high body temperature; skin may be hot and dry OR sweaty.",
                "Call local emergency services immediately. Move to a cool place, remove excess clothing and begin rapid active cooling: cold-water immersion if feasible and safely supervised, or wet the skin, fan continuously and apply cold wet cloths/ice packs to neck, armpits and groin. Stay with the person.",
                "Do not delay emergency help while trying to measure temperature. Do not give anything by mouth to a confused, unconscious or seizing person.",
                "Emergency medical care is essential even if the person seems to improve.",
                "CDC/NIOSH Heat-related Illnesses; AHA/Red Cross 2024"),

            new SafetyScenario("electrical", "Electric shock / electrical injury",
                "Contact burns, muscle spasm, numbness, chest pain, palpitations, confusion, collapse or breathing difficulty.",
                "Do not touch the person while they may still be in contact with electricity. Switch off power at the source if safe; otherwise keep away and call emergency services. Once safe, check responsiveness and breathing; begin CPR/AED only if trained and indicated.",
                "Never use water or touch exposed wires/equipment to free someone. Do not assume a small skin mark means a minor injury.",
                "Emergency medical assessment is required after significant electric shock, loss of consciousness, chest symptoms, burns or pregnancy.",
                "WHO Burns Fact Sheet; established emergency electrical-injury guidance"),

            new SafetyScenario("cold_injury", "Cold injury / frostbite",
                "Numbness, tingling, pale or waxy skin, hard skin, loss of sensation; rewarming can be painful.",
                "Move to a warm shelter, remove wet clothing and protect the area. Rewarm only if refreezing is not possible; seek urgent medical care for suspected frostbite. Handle the affected tissue gently.",
                "Do not rub or massage frozen tissue, use direct fire/heaters, or walk on frostbitten feet if avoidable. Do not thaw if refreezing may occur.",
                "Urgent medical care for suspected frostbite, persistent numbness, hard/waxy skin or hypothermia symptoms.",
                "CDC/NIOSH environmental illness guidance"),

            new SafetyScenario("spill", "Chemical spill / contamination",
                "Unknown vapour, visible spill, strong odour, irritation, fire risk or people becoming unwell.",
                "Warn others, isolate the area and leave by a safe route. Alert the instructor/lab supervisor. Use the spill procedure and SDS; only trained, equipped personnel should handle cleanup. Prevent entry and avoid spreading contamination.",
                "Do not touch, smell closely, sweep or wash an unknown spill down a drain. Do not attempt cleanup without the correct spill kit, PPE and training.",
                "Evacuate and call emergency services for large, volatile, reactive, toxic, fire-involved or unknown spills, or anyone symptomatic.",
                "OSHA laboratory safety principles; chemical SDS and local emergency plan")
        };
    }
}

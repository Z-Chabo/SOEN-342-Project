from copy import deepcopy
import xml.etree.ElementTree as ET

source = "/Users/josephippolito/Desktop/SOEN 342/Project/ssds/-Class Diagram Iteration 3.drawio"
target = "Documentation/Class Diagram Iteration 3 - reviewed.drawio"

tree = ET.parse(source)
diagram = tree.getroot().find("diagram[@name='Current implementation and planned additions']")
root = diagram.find("mxGraphModel/root")
cells = {cell.get("id"): cell for cell in root.findall("mxCell")}

# Clearer relation labels on existing associations.
labels = {
    "p0-a-p": "patient",
    "p0-w-p": "patient",
    "p0-a-pro": "booked with professional",
    "p0-av-pro": "availability for professional",
    "p0-a-status": "status",
    "p0-a-method": "booking method",
    "p0-w-type": "request type",
    "p5-ref-prof": "issued by",
    "p5-ref-app": "results in",
    "p5-resource-allocation": "reserved by allocations",
    "p5-alloc-app": "for appointment",
    "planned-edge-arrival": "records arrival for",
    "planned-edge-referrals": "manages referrals",
    "planned-edge-allocate": "creates and releases allocations",
    "planned-edge-allocation-booking": "checks and reserves required resources",
    "planned-edge-audit": "creates audit entries",
    "planned-edge-audit-user": "performed by actor",
    "planned-edge-search": "adds required patient search operations",
    "planned-edge-service-resource": "requires resource type",
    "planned-edge-clinic-professional": "practices at",
}
for cell_id, label in labels.items():
    if cell_id in cells:
        cells[cell_id].set("value", label)

# Referral must specify a specialty, a professional, or both. ReferringProfessional
# remains a separate required association (multiplicity 1 at its end).
cells["p5-referral-body"].set(
    "value",
    "referralId\nclinicalReason\npriority\nstatus\nrequestedSpecialty [0..1]\nrequestedProfessional [0..1]\n{at least one requested target required}",
)

# One allocation refers to exactly one resource; a resource has zero or many
# allocations over time. Existing edge endpoints are Resource -> ResourceAllocation.
cells["p5-resource-allocation-source"].set("value", "0..*")
cells["p5-resource-allocation-target"].set("value", "1")

# A referral belongs to exactly one patient; a patient can have zero or many referrals.
if "p5-referral-patient" not in cells:
    edge = ET.Element("mxCell", {
        "id": "p5-referral-patient", "edge": "1", "parent": "1",
        "source": "p5-referral", "target": "p0-patient", "value": "belongs to patient",
        "style": "edgeStyle=orthogonalEdgeStyle;rounded=0;orthogonalLoop=1;jettySize=auto;html=1;endArrow=none;endFill=0;defaultLabelBackgroundColor=page;",
    })
    geo = ET.SubElement(edge, "mxGeometry", {"relative": "1", "as": "geometry"})
    pts = ET.SubElement(geo, "Array", {"as": "points"})
    for x, y in [(5720, 2690), (5400, 2690), (5400, 2550), (720, 2550), (720, 440)]:
        ET.SubElement(pts, "mxPoint", {"x": str(x), "y": str(y)})
    root.append(edge)
    for cid, val, x, y in [
        ("p5-referral-patient-ref-end", "1", 5750, 2680),
        ("p5-referral-patient-patient-end", "0..*", 650, 440),
    ]:
        label = ET.SubElement(root, "mxCell", {
            "id": cid, "parent": "1", "vertex": "1", "value": val,
            "style": "text;html=1;whiteSpace=wrap;strokeColor=none;fillColor=none;align=center;verticalAlign=middle;rounded=0;",
        })
        ET.SubElement(label, "mxGeometry", {"x": str(x), "y": str(y), "width": "60", "height": "30", "as": "geometry"})

# Clarify the filter's current implementation and its intended full-referral behavior.
notes = "Default start date: today at midnight (inclusive). Cancelled appointments are excluded. Clinic times become UTC.\nCurrent referral-type export matches the appointment's optional text classification. With the planned referral workflow, selection should use linked Referral records. Exported events omit RAMQ/insurance details, diagnoses, other confidential clinical data, and patient names in professional calendars."
for cell in root.findall("mxCell"):
    if cell.get("id") == "p4-detail-notes":
        cell.set("value", notes)

# Include required business-rule callouts on the target design page.
if "p5-rules-note" not in cells:
    note = ET.SubElement(root, "mxCell", {
        "id": "p5-rules-note", "parent": "1", "vertex": "1",
        "value": "Iteration III rules to enforce\n• Appointment start &lt; end\n• Booked time is within professional availability\n• No overlapping appointments for a professional (adjacent slots are allowed)\n• No overlapping active allocations for a resource\n• Referrals require a referrer and a requested specialty/professional",
        "style": "rounded=1;whiteSpace=wrap;html=1;align=left;verticalAlign=top;spacing=10;fillColor=#fff2cc;strokeColor=#d6b656;fontSize=14;",
    })
    ET.SubElement(note, "mxGeometry", {"x": "5850", "y": "3650", "width": "1410", "height": "220", "as": "geometry"})

tree.write(target, encoding="UTF-8", xml_declaration=True)
ET.parse(target)
print(target)

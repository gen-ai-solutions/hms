/**
 * English text for every screen. All visible words live in a messages file,
 * never inline in components, so adding Urdu means adding one file.
 * The Urdu file must have exactly the same shape (TypeScript enforces it).
 */
export const en = {
  app: {
    name: "HMS",
    tagline: "Digital hospital management",
    description:
      "One platform for hospitals to run appointments, clinic days and patient records. Features arrive stage by stage.",
  },
  status: {
    heading: "System status",
    checking: "Checking…",
    api: "API",
    database: "Database",
    version: "Version",
    online: "Connected",
    offline: "Not reachable",
    healthy: "Healthy",
    unhealthy: "Not healthy",
    unknown: "Unknown",
  },
  footer: {
    stage: "HMS",
  },
  common: {
    save: "Save",
    saving: "Saving…",
    cancel: "Cancel",
    back: "Back",
    edit: "Edit",
    search: "Search",
    all: "All",
    previous: "Previous",
    next: "Next",
    pageOf: "Page {page} of {total}",
    noResults: "Nothing to show yet.",
    saved: "Saved.",
    logout: "Log out",
    loggedInAs: "Signed in as {name}",
    yes: "Yes",
    no: "No",
    optional: "optional",
    unlimited: "No limit",
    required: "Required",
  },
  login: {
    title: "Log in",
    phone: "Phone number",
    phoneHint: "Your mobile number, for example 0300 1234567",
    password: "Password",
    submit: "Log in",
    submitting: "Logging in…",
    sessionEnded: "Your session ended. Please log in again.",
  },
  account: {
    changePasswordTitle: "Change your password",
    mustChangeNotice: "Your account was created with a temporary password. Choose your own password to continue.",
    currentPassword: "Current password",
    newPassword: "New password",
    newPasswordHint: "At least 8 characters. A short sentence is easy to remember and hard to guess.",
    changePassword: "Change password",
    passwordChanged: "Your password has been changed. Other devices have been logged out.",
  },
  platform: {
    areaName: "Platform",
    loginTitle: "Platform owner login",
    loginDescription: "Manage the hospitals on the HMS platform.",
    hospitals: "Hospitals",
    account: "Account",
    newHospital: "Add hospital",
    hospitalsDescription: "Every customer hospital on the platform. Removed hospitals are hidden unless you filter for them.",
    name: "Name",
    slug: "Address name",
    slugHint: "Used in the hospital's web address. Lowercase letters, digits and hyphens, 3 to 40 characters. Cannot be changed later.",
    status: "Status",
    plan: "Plan",
    city: "City",
    created: "Added",
    timeZone: "Time zone",
    timeZoneHint: "IANA name, for example Asia/Karachi. Slots and reports use it.",
    contactPhone: "Contact phone",
    contactEmail: "Contact email",
    address: "Address",
    details: "Details",
    planAndLimits: "Plan and limits",
    planHint: "Leave the limits empty to use the plan's defaults.",
    maxDoctors: "Doctors",
    maxStaff: "Staff accounts",
    maxMonthlyAppointments: "Appointments per month",
    useDefaults: "Use the plan's default limits",
    statusActions: "Status",
    pause: "Pause hospital",
    pauseConfirm: "Pause this hospital? Nobody there will be able to log in until you resume it.",
    resume: "Resume hospital",
    remove: "Remove hospital",
    removeConfirm: "Remove this hospital from the platform? Its address stops working and this cannot be undone. Its records are kept.",
    pausedNotice: "This hospital is paused. Its users cannot log in.",
    removedNotice: "This hospital has been removed from the platform. Its records are kept, but nothing can be changed.",
    created_ok: "Hospital added.",
    statusActive: "Active",
    statusPaused: "Paused",
    statusRemoved: "Removed",
    publicPage: "Open public page",
  },
  hospitalPublic: {
    departments: "Departments",
    noDepartments: "This hospital has not listed its departments yet.",
    contact: "Contact",
    notFoundTitle: "Hospital not found",
    notFoundBody: "There is no hospital at this address. Check the link you were given.",
    pausedTitle: "Service paused",
    pausedBody: "This hospital's online service is paused. Please contact the hospital directly.",
    staffLogin: "Log in",
  },
} as const;

/** Replaces {name} placeholders: t("Page {page}", { page: 2 }). */
export function fill(template: string, values: Record<string, string | number>): string {
  return template.replace(/\{(\w+)\}/g, (match, key: string) => (key in values ? String(values[key]) : match));
}

/** The shape every language file must match. */
export type Messages = {
  [Section in keyof typeof en]: { [Key in keyof (typeof en)[Section]]: string };
};

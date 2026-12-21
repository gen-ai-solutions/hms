import { describe, expect, it } from "vitest";
import { describeAuditDetails } from "./audit";

describe("describeAuditDetails", () => {
  it("shows before and after for changes", () => {
    expect(describeAuditDetails({ fullName: { before: "Ali", after: "Ali Raza" } })).toEqual(["fullName: Ali → Ali Raza"]);
  });

  it("never shows the value of an encrypted field", () => {
    expect(describeAuditDetails({ nationalIdEncrypted: { changed: true } })).toEqual(["nationalIdEncrypted: changed"]);
  });

  it("handles created, removed, empty and plain values", () => {
    expect(describeAuditDetails({ role: { after: "Doctor" } })).toEqual(["role: Doctor"]);
    expect(describeAuditDetails({ email: { before: "a@b.pk" } })).toEqual(["email: a@b.pk (removed)"]);
    expect(describeAuditDetails({ bloodGroup: { before: null, after: "OPositive" } })).toEqual(["bloodGroup: — → OPositive"]);
    expect(describeAuditDetails({ lockedOut: false })).toEqual(["lockedOut: false"]);
    expect(describeAuditDetails(null)).toEqual([]);
    expect(describeAuditDetails([1, 2])).toEqual([]);
  });
});

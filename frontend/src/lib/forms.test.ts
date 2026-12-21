import { describe, expect, it } from "vitest";
import { bool, int, raw, text } from "./forms";

describe("form readers", () => {
  const form = new FormData();
  form.set("name", "  City Hospital ");
  form.set("empty", "   ");
  form.set("password", "  keep spaces ");
  form.set("count", "12");
  form.set("bad", "1.5");
  form.set("check", "on");

  it("trims text and treats blanks as missing", () => {
    expect(text(form, "name")).toBe("City Hospital");
    expect(text(form, "empty")).toBeNull();
    expect(text(form, "absent")).toBeNull();
  });

  it("keeps passwords exactly as typed", () => {
    expect(raw(form, "password")).toBe("  keep spaces ");
  });

  it("reads whole numbers only", () => {
    expect(int(form, "count")).toBe(12);
    expect(int(form, "bad")).toBeNull();
    expect(int(form, "empty")).toBeNull();
  });

  it("reads checkboxes", () => {
    expect(bool(form, "check")).toBe(true);
    expect(bool(form, "absent")).toBe(false);
  });
});

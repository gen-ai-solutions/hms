import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { getMessages } from "@/i18n";
import { SystemStatusCard } from "./SystemStatusCard";

const messages = getMessages().status;

describe("SystemStatusCard", () => {
  it("shows a checking message while loading", () => {
    render(<SystemStatusCard messages={messages} />);

    expect(screen.getByRole("status")).toHaveTextContent(messages.checking);
  });

  it("shows API, database and version when online", () => {
    render(<SystemStatusCard status={{ api: "online", version: "0.1.0", database: "healthy" }} messages={messages} />);

    expect(screen.getByText(messages.online)).toBeInTheDocument();
    expect(screen.getByText(messages.healthy)).toBeInTheDocument();
    expect(screen.getByText("0.1.0")).toBeInTheDocument();
  });

  it("shows only the API line when offline", () => {
    render(<SystemStatusCard status={{ api: "offline" }} messages={messages} />);

    expect(screen.getByText(messages.offline)).toBeInTheDocument();
    expect(screen.queryByText(messages.database)).not.toBeInTheDocument();
  });
});

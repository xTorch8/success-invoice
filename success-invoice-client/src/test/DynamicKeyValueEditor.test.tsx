import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { DynamicKeyValueEditor } from "../components/ui/DynamicKeyValueEditor";

describe("DynamicKeyValueEditor", () => {
	it("commits typed dynamic fields immediately without requiring a separate Add click", async () => {
		const user = userEvent.setup();
		const onChange = vi.fn();

		render(<DynamicKeyValueEditor value={{}} onChange={onChange} />);

		await user.type(screen.getByLabelText(/field name 1/i), "NPWP");
		await user.type(screen.getByLabelText(/value for npwp/i), "01.234.567");

		expect(onChange).toHaveBeenLastCalledWith({ NPWP: "01.234.567" });
	});

	it("adds additional rows and removes existing fields", async () => {
		const user = userEvent.setup();
		const onChange = vi.fn();

		render(<DynamicKeyValueEditor value={{ Branch: "Jakarta" }} onChange={onChange} />);

		expect(screen.getByDisplayValue("Branch")).toBeInTheDocument();

		await user.click(screen.getByRole("button", { name: /add field/i }));
		await user.type(screen.getByLabelText(/field name 2/i), "Tier");
		await user.type(screen.getByLabelText(/value for tier/i), "VIP");

		expect(onChange).toHaveBeenLastCalledWith({ Branch: "Jakarta", Tier: "VIP" });

		await user.click(screen.getByRole("button", { name: /remove branch/i }));
		expect(onChange).toHaveBeenLastCalledWith({ Tier: "VIP" });
	});
});

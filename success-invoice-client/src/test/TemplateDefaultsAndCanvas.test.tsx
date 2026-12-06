import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { describe, expect, it, vi } from "vitest";
import { createBlankLayout, createDefaultLayout, previewNumberingLocally, resolvePaperDimensions } from "../components/invoices/templateDefaults";
import { FreeformCanvas } from "../components/invoices/FreeformCanvas";
import { TemplateBuilderPage } from "../pages/templates/TemplateBuilderPage";
import { ToastProvider } from "../contexts/ToastContext";

vi.mock("../contexts/AuthContext", () => ({
	useAuth: () => ({
		user: { fullName: "Evan", companyName: "Success Corp", companyAddress: "Jakarta", email: "e@test.com" },
		companyLogoObjectUrl: null,
		refreshProfile: vi.fn(),
	}),
}));

describe("Flexible Template Paper Sizes, Numbering, Shapes, and Shortcuts", () => {
	it("resolves compact presets (Thermal80mm, A5), landscape orientation, and custom dimensions", () => {
		expect(resolvePaperDimensions("Thermal80mm")).toEqual({ widthMm: 80, heightMm: 200 });
		expect(resolvePaperDimensions("A5", undefined, undefined, "Landscape")).toEqual({
			widthMm: 210,
			heightMm: 148,
		});
		expect(resolvePaperDimensions("Custom", 120, 180, "Portrait")).toEqual({
			widthMm: 120,
			heightMm: 180,
		});
	});

	it("previews user-defined invoice numbering patterns accurately", () => {
		const result = previewNumberingLocally(
			{
				pattern: "SI/{YYYY}/{MM}/{CUST_CODE}-{SEQ:4}",
				sequenceStart: 7,
				sequenceStep: 1,
				resetFrequency: "Monthly",
				allowManualOverride: false,
			},
			7,
			"acme01",
			new Date(2026, 11, 1),
		);
		expect(result).toBe("SI/2026/12/ACME01-0007");
	});

	it("renders custom canvas background, shapes, and allows selecting elements", async () => {
		const user = userEvent.setup();
		const onSelect = vi.fn();
		const layout = {
			...createBlankLayout(148),
			canvasBackgroundColor: "#EEF6FF",
			elements: [
				...createDefaultLayout(148, 210).elements,
				{
					id: "shape_1",
					type: "shape_rect" as const,
					label: "Banner Box",
					xMm: 0,
					yMm: 0,
					widthMm: 148,
					heightMm: 20,
					zIndex: 0,
					visible: true,
					flowMode: "fixed" as const,
					style: { backgroundColor: "#172554", borderWidthPt: 0, opacity: 100 },
					props: {},
				},
			],
		};

		render(
			<FreeformCanvas
				widthMm={148}
				heightMm={210}
				layout={layout}
				selectedId={null}
				onSelect={onSelect}
				onUpdateElement={() => {}}
				zoom={0.8}
				showGrid
			/>,
		);

		const paper = screen.getByTestId("freeform-canvas-paper");
		expect(paper).toHaveStyle({ backgroundColor: "#EEF6FF" });

		await user.click(screen.getByTestId("canvas-el-shape_1"));
		expect(onSelect).toHaveBeenCalledWith("shape_1", false);
	});

	it("deletes the selected component when pressing Backspace or Delete in TemplateBuilderPage", async () => {
		const user = userEvent.setup();

		render(
			<ToastProvider>
				<MemoryRouter>
					<TemplateBuilderPage />
				</MemoryRouter>
			</ToastProvider>,
		);

		const customerEl = screen.getByTestId("canvas-el-el_customer");
		await user.click(customerEl);
		await user.keyboard("{Backspace}");
		expect(screen.queryByTestId("canvas-el-el_customer")).not.toBeInTheDocument();

		const logoEl = screen.getByTestId("canvas-el-el_logo");
		await user.click(logoEl);
		await user.keyboard("{Delete}");
		expect(screen.queryByTestId("canvas-el-el_logo")).not.toBeInTheDocument();

		// Undo restores the deleted element
		await user.click(screen.getByRole("button", { name: /^undo$/i }));
		expect(screen.getByTestId("canvas-el-el_logo")).toBeInTheDocument();

		// Redo removes it again
		await user.click(screen.getByRole("button", { name: /^redo$/i }));
		expect(screen.queryByTestId("canvas-el-el_logo")).not.toBeInTheDocument();
	});

	it("adds shapes from Elements drawer and switches between Layers and Page panels", async () => {
		const user = userEvent.setup();

		render(
			<ToastProvider>
				<MemoryRouter>
					<TemplateBuilderPage />
				</MemoryRouter>
			</ToastProvider>,
		);

		await user.click(screen.getByRole("button", { name: /triangle/i }));
		expect(screen.getByDisplayValue("Triangle")).toBeInTheDocument();

		await user.click(screen.getByRole("button", { name: /^layers$/i }));
		expect(screen.getByText(/layers \(/i)).toBeInTheDocument();

		await user.click(screen.getByRole("button", { name: /^page$/i }));
		expect(screen.getByText(/canvas background/i)).toBeInTheDocument();
	});

	it("supports direct text inside shapes, upload image element, customizable product table, and from-scratch custom table", async () => {
		const user = userEvent.setup();

		render(
			<ToastProvider>
				<MemoryRouter>
					<TemplateBuilderPage />
				</MemoryRouter>
			</ToastProvider>,
		);

		const paper = screen.getByTestId("freeform-canvas-paper");

		// 1. Add a Diamond shape and type text directly into it
		await user.click(screen.getByRole("button", { name: /diamond/i }));
		const shapeTextInput = screen.getByLabelText(/shape text/i);
		await user.type(shapeTextInput, "VIP BADGE");
		expect(within(paper).getByText("VIP BADGE")).toBeInTheDocument();

		// 2. Add an Upload Image element and verify image upload controls appear
		await user.click(screen.getByRole("button", { name: /upload image/i }));
		expect(screen.getByLabelText(/upload image file/i)).toBeInTheDocument();
		expect(screen.getByLabelText(/image fit/i)).toBeInTheDocument();

		// 3. Select the default Product Table, switch layout variant to grid, and add Tax % column
		await user.click(screen.getByTestId("canvas-el-el_items"));
		await user.selectOptions(screen.getByLabelText(/table layout style/i), "grid");
		await user.selectOptions(screen.getByLabelText(/add product column/i), "taxRate");
		expect(within(paper).getByText("Tax %")).toBeInTheDocument();

		// 4. Add a Custom Table from scratch, add a row, and edit cell content
		await user.click(screen.getByRole("button", { name: /custom table/i }));
		const cellInput = screen.getByLabelText("Row 1 Col 1");
		await user.clear(cellInput);
		await user.type(cellInput, "Bank Name");
		expect(within(paper).getByText("Bank Name")).toBeInTheDocument();
	});
});

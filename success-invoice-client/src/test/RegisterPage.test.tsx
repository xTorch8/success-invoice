import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { RegisterPage } from '../pages/auth/AuthPages';

vi.mock('../api/endpoints', () => ({
  authApi: {
    getJobOptions: vi.fn().mockResolvedValue(['Business Owner / Founder', 'Finance & Accounting', 'Other']),
    register: vi.fn().mockResolvedValue({ is_success: true, message: 'Check email' }),
  },
}));

describe('RegisterPage', () => {
  it('renders selectable Job dropdown and reveals custom job field when Other is chosen', async () => {
    const user = userEvent.setup();

    render(
      <MemoryRouter>
        <RegisterPage />
      </MemoryRouter>,
    );

    const jobSelect = await screen.findByLabelText(/job \/ role/i);
    expect(jobSelect).toBeInTheDocument();

    await user.selectOptions(jobSelect, 'Other');
    expect(screen.getByLabelText(/specify your job/i)).toBeInTheDocument();
  });

  it('validates password confirmation match before submitting', async () => {
    const user = userEvent.setup();

    render(
      <MemoryRouter>
        <RegisterPage />
      </MemoryRouter>,
    );

    await user.type(screen.getByLabelText(/full name/i), 'Jane Doe');
    await user.type(screen.getByLabelText(/email address/i), 'jane@acme.com');
    await user.type(screen.getByLabelText(/^password/i), 'StrongPass1!');
    await user.type(screen.getByLabelText(/confirm password/i), 'MismatchPass1!');
    await user.click(screen.getByRole('button', { name: /create account/i }));

    expect(screen.getByText(/password and confirm password must match/i)).toBeInTheDocument();
  });
});


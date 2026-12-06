import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { DataTable, type DataTableColumn } from '../components/ui/DataTable';

interface SampleRow {
  id: string;
  code: string;
  name: string;
}

const columns: DataTableColumn<SampleRow>[] = [
  { key: 'code', header: 'Code', render: (r) => r.code },
  { key: 'name', header: 'Name', render: (r) => r.name },
];

describe('DataTable', () => {
  it('supports sorting on every column and page size selection (10, 25, 50, 100)', async () => {
    const user = userEvent.setup();
    const onSortChange = vi.fn();
    const onPageSizeChange = vi.fn();
    const onPageChange = vi.fn();
    const onSearchChange = vi.fn();

    render(
      <DataTable
        columns={columns}
        rows={[
          { id: '1', code: 'C-001', name: 'Alpha' },
          { id: '2', code: 'C-002', name: 'Beta' },
        ]}
        rowKey={(r) => r.id}
        isLoading={false}
        search=""
        onSearchChange={onSearchChange}
        sortBy="code"
        sortDirection="asc"
        onSortChange={onSortChange}
        pageNumber={1}
        pageSize={10}
        totalCount={30}
        onPageChange={onPageChange}
        onPageSizeChange={onPageSizeChange}
        emptyState={<div>No rows</div>}
      />,
    );

    // Click both sortable headers
    await user.click(screen.getByRole('button', { name: /code/i }));
    expect(onSortChange).toHaveBeenCalledWith('code');

    await user.click(screen.getByRole('button', { name: /name/i }));
    expect(onSortChange).toHaveBeenCalledWith('name');

    // Verify all required page sizes (10, 25, 50, 100)
    const select = screen.getByLabelText(/rows per page/i);
    expect(screen.getByRole('option', { name: '10' })).toBeInTheDocument();
    expect(screen.getByRole('option', { name: '25' })).toBeInTheDocument();
    expect(screen.getByRole('option', { name: '50' })).toBeInTheDocument();
    expect(screen.getByRole('option', { name: '100' })).toBeInTheDocument();

    await user.selectOptions(select, '25');
    expect(onPageSizeChange).toHaveBeenCalledWith(25);

    await user.click(screen.getByRole('button', { name: /next page/i }));
    expect(onPageChange).toHaveBeenCalledWith(2);
  });

  it('renders empty state when rows are empty and error state with retry', async () => {
    const user = userEvent.setup();
    const onRetry = vi.fn();

    const { rerender } = render(
      <DataTable
        columns={columns}
        rows={[]}
        rowKey={(r) => r.id}
        isLoading={false}
        search=""
        onSearchChange={() => {}}
        sortBy="code"
        sortDirection="desc"
        onSortChange={() => {}}
        pageNumber={1}
        pageSize={10}
        totalCount={0}
        onPageChange={() => {}}
        onPageSizeChange={() => {}}
        emptyState={<div>Empty Customers</div>}
      />,
    );

    expect(screen.getByText('Empty Customers')).toBeInTheDocument();

    rerender(
      <DataTable
        columns={columns}
        rows={[]}
        rowKey={(r) => r.id}
        isLoading={false}
        error="Database timeout"
        onRetry={onRetry}
        search=""
        onSearchChange={() => {}}
        sortBy="code"
        sortDirection="desc"
        onSortChange={() => {}}
        pageNumber={1}
        pageSize={10}
        totalCount={0}
        onPageChange={() => {}}
        onPageSizeChange={() => {}}
        emptyState={<div>Empty Customers</div>}
      />,
    );

    expect(screen.getByText('Database timeout')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /retry/i }));
    expect(onRetry).toHaveBeenCalledTimes(1);
  });
});


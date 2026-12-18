const App = {
    setup() {
        const state = Vue.reactive({
            capabilityEnabled: true,
            mainData: [],
            products: [],
            deleteMode: false,
            mainTitle: null,
            id: '',
            prescriptionDate: '',
            patientName: '',
            patientPhone: '',
            patientAge: null,
            doctorName: '',
            doctorRegNo: '',
            status: 0,
            notes: '',
            items: [],
            errors: { patientName: '', doctorName: '' },
            isSubmitting: false
        });

        const mainGridRef = Vue.ref(null);
        const mainModalRef = Vue.ref(null);

        const toDateInput = (value) => {
            if (!value) return '';
            const d = new Date(value);
            if (isNaN(d)) return '';
            return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
        };

        const resetFormState = () => {
            state.id = '';
            state.prescriptionDate = toDateInput(new Date());
            state.patientName = '';
            state.patientPhone = '';
            state.patientAge = null;
            state.doctorName = '';
            state.doctorRegNo = '';
            state.status = 0;
            state.notes = '';
            state.items = [];
            state.errors = { patientName: '', doctorName: '' };
        };

        const validateForm = () => {
            state.errors = { patientName: '', doctorName: '' };
            let isValid = true;
            if (state.deleteMode) return true;
            if (!state.patientName) { state.errors.patientName = 'Patient name is required.'; isValid = false; }
            if (!state.doctorName) { state.errors.doctorName = 'Doctor name is required.'; isValid = false; }
            return isValid;
        };

        const services = {
            getMainData: async () => await AxiosManager.get('/Prescription/GetPrescriptionList', {}),
            getProducts: async () => await AxiosManager.get('/Product/GetProductList', {}),
            getItems: async (prescriptionId) => await AxiosManager.get(`/Prescription/GetPrescriptionItemList?prescriptionId=${encodeURIComponent(prescriptionId)}`, {}),
            createMainData: async (payload) => await AxiosManager.post('/Prescription/CreatePrescription', payload),
            updateMainData: async (payload) => await AxiosManager.post('/Prescription/UpdatePrescription', payload),
            deleteMainData: async (id, deletedById) => await AxiosManager.post('/Prescription/DeletePrescription', { id, deletedById }),
        };

        const methods = {
            populateMainData: async () => {
                const response = await services.getMainData();
                state.mainData = (response?.data?.content?.data ?? []).map(item => ({
                    ...item,
                    prescriptionDate: item.prescriptionDate ? new Date(item.prescriptionDate) : null
                }));
            },
            populateProducts: async () => {
                const response = await services.getProducts();
                state.products = response?.data?.content?.data ?? [];
            }
        };

        const handler = {
            addItem: () => state.items.push({ productId: '', dosage: '', quantity: 1, instructions: '' }),
            removeItem: (idx) => state.items.splice(idx, 1),
            handleSubmit: async function () {
                try {
                    state.isSubmitting = true;
                    if (!validateForm()) return;

                    const userId = StorageManager.getUserId();
                    const items = state.items.filter(i => i.productId).map(i => ({
                        productId: i.productId, dosage: i.dosage, quantity: i.quantity || 1, instructions: i.instructions
                    }));
                    const header = {
                        prescriptionDate: state.prescriptionDate || null,
                        patientName: state.patientName,
                        patientPhone: state.patientPhone,
                        patientAge: state.patientAge,
                        doctorName: state.doctorName,
                        doctorRegNo: state.doctorRegNo,
                        notes: state.notes,
                        items
                    };

                    const response = state.deleteMode
                        ? await services.deleteMainData(state.id, userId)
                        : state.id === ''
                            ? await services.createMainData({ ...header, createdById: userId })
                            : await services.updateMainData({ ...header, id: state.id, status: state.status, updatedById: userId });

                    if (response.data.code === 200) {
                        await methods.populateMainData();
                        mainGrid.refresh();
                        mainModal.obj.hide();
                        Swal.fire({ icon: 'success', title: state.deleteMode ? 'Prescription Deleted' : (state.id ? 'Prescription Updated' : 'Prescription Created') });
                    } else {
                        Swal.fire({ icon: 'error', title: 'Save Failed', text: response.data.message ?? 'Please check your data.', confirmButtonText: 'Try Again' });
                    }
                } catch (error) {
                    Swal.fire({ icon: 'error', title: 'An Error Occurred', text: error.response?.data?.message ?? 'Please try again.', confirmButtonText: 'OK' });
                } finally {
                    state.isSubmitting = false;
                }
            }
        };

        Vue.onMounted(async () => {
            try {
                await SecurityManager.authorizePage(['Prescriptions']);
                await SecurityManager.validateToken();

                state.capabilityEnabled = await BusinessProfileManager.hasCapability('Prescriptions');
                if (!state.capabilityEnabled) return;

                await methods.populateProducts();
                await methods.populateMainData();
                mainGrid.create(state.mainData);
                mainModal.create();
                mainModalRef.value?.addEventListener('hidden.bs.modal', resetFormState);
            } catch (e) {
                console.error('PrescriptionList failed to initialise', e);
            }
        });

        Vue.onUnmounted(() => {
            mainModalRef.value?.removeEventListener('hidden.bs.modal', resetFormState);
        });

        const mainGrid = {
            obj: null,
            create: (dataSource) => {
                mainGrid.obj = new ej.grids.Grid({
                    height: '360px',
                    dataSource: dataSource,
                    allowFiltering: true,
                    allowSorting: true,
                    allowSelection: true,
                    allowResizing: true,
                    allowPaging: true,
                    filterSettings: { type: 'CheckBox' },
                    searchSettings: { keyDelay: 150, searchAsType: true },
                    pageSettings: { currentPage: 1, pageSize: 50, pageSizes: ["10", "20", "50", "100", "All"] },
                    selectionSettings: { persistSelection: true, type: 'Single' },
                    autoFit: true,
                    showColumnMenu: true,
                    gridLines: 'Horizontal',
                    columns: [
                        { type: 'checkbox', width: 60 },
                        { field: 'id', isPrimaryKey: true, headerText: 'Id', visible: false },
                        { field: 'number', headerText: 'Rx No.', width: 130, minWidth: 110 },
                        { field: 'prescriptionDate', headerText: 'Date', width: 120, format: 'dd/MM/yyyy', textAlign: 'Center' },
                        { field: 'patientName', headerText: 'Patient', width: 180, minWidth: 140 },
                        { field: 'doctorName', headerText: 'Doctor', width: 180, minWidth: 140 },
                        { field: 'itemCount', headerText: 'Items', width: 90, textAlign: 'Right' },
                        {
                            field: 'statusText', headerText: 'Status', width: 120, textAlign: 'Center',
                            template: '${if(status == 0)}<span class="badge bg-primary">Active</span>${else}${if(status == 1)}<span class="badge bg-success">Dispensed</span>${else}<span class="badge bg-secondary">Cancelled</span>${/if}${/if}'
                        }
                    ],
                    toolbar: [
                        'Search',
                        { type: 'Separator' },
                        { text: 'Add', tooltipText: 'Add', prefixIcon: 'e-add', id: 'AddCustom' },
                        { text: 'Edit', tooltipText: 'Edit', prefixIcon: 'e-edit', id: 'EditCustom' },
                        { text: 'Delete', tooltipText: 'Delete', prefixIcon: 'e-delete', id: 'DeleteCustom' }
                    ],
                    dataBound: function () {
                        mainGrid.obj.toolbarModule.enableItems(['EditCustom', 'DeleteCustom'], false);
                    },
                    rowSelected: () => {
                        mainGrid.obj.toolbarModule.enableItems(['EditCustom', 'DeleteCustom'], mainGrid.obj.getSelectedRecords().length === 1);
                    },
                    rowDeselected: () => {
                        mainGrid.obj.toolbarModule.enableItems(['EditCustom', 'DeleteCustom'], mainGrid.obj.getSelectedRecords().length === 1);
                    },
                    toolbarClick: async (args) => {
                        if (args.item.id === 'AddCustom') {
                            resetFormState();
                            state.deleteMode = false;
                            state.mainTitle = 'Add Prescription';
                            mainModal.obj.show();
                        }
                        const selected = mainGrid.obj.getSelectedRecords()[0];
                        if (args.item.id === 'EditCustom' && selected) {
                            state.deleteMode = false;
                            state.mainTitle = 'Edit Prescription';
                            state.id = selected.id ?? '';
                            state.prescriptionDate = toDateInput(selected.prescriptionDate);
                            state.patientName = selected.patientName ?? '';
                            state.patientPhone = selected.patientPhone ?? '';
                            state.patientAge = selected.patientAge ?? null;
                            state.doctorName = selected.doctorName ?? '';
                            state.doctorRegNo = selected.doctorRegNo ?? '';
                            state.status = selected.status ?? 0;
                            state.notes = selected.notes ?? '';
                            const resp = await services.getItems(state.id);
                            state.items = (resp?.data?.content?.data ?? []).map(i => ({
                                productId: i.productId, dosage: i.dosage, quantity: i.quantity, instructions: i.instructions
                            }));
                            mainModal.obj.show();
                        }
                        if (args.item.id === 'DeleteCustom' && selected) {
                            state.deleteMode = true;
                            state.mainTitle = 'Delete Prescription?';
                            state.id = selected.id ?? '';
                            state.patientName = selected.patientName ?? '';
                            state.doctorName = selected.doctorName ?? '';
                            mainModal.obj.show();
                        }
                    }
                });
                mainGrid.obj.appendTo(mainGridRef.value);
                GridHeightManager.apply(mainGrid.obj, mainGridRef.value);
            },
            refresh: () => {
                mainGrid.obj.setProperties({ dataSource: state.mainData });
            }
        };

        const mainModal = {
            obj: null,
            create: () => {
                mainModal.obj = new bootstrap.Modal(mainModalRef.value, { backdrop: 'static', keyboard: false });
            }
        };

        return { mainGridRef, mainModalRef, state, handler };
    }
};

Vue.createApp(App).mount('#app');

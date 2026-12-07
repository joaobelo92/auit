"""Solver for the PythonBackend.

It spins up a server that listens for optimization requests from AUIT
and responds with the Pareto optimal solutions to the layout optimization
problem."""

import zmq
import optimization
import networking.layout

# Port of the evaluation server in AUIT (PythonServer.cs)
AUIT_PORT = 5556


def optimize_layout(
    manager_id: str, n_objectives: int, n_constraints: int, initial_layout: networking.layout.Layout
) -> tuple[str, list[networking.layout.Layout], networking.layout.Layout]:
    """Return the Pareto optimal solutions to the layout optimization problem
    and a suggested layout."""
    # Reuse the process-wide context and close the socket after each request
    socket = zmq.Context.instance().socket(zmq.REQ)
    try:
        socket.connect(f"tcp://localhost:{AUIT_PORT}")

        # Generate the Pareto optimal layouts and the suggested layout
        layouts, suggested_layout = optimization.generate_pareto_optimal_layouts_and_suggested(
            manager_id, n_objectives, n_constraints, initial_layout, socket
        )
    finally:
        socket.close(linger=0)

    # Return the Pareto optimal solutions
    return manager_id, layouts, suggested_layout


def main():
    """Main function."""
    # Imported here because server imports this module; a module-level import
    # made `python server.py` fail with a circular ImportError
    import server

    return server.run_server(port=5555)


if __name__ == "__main__":
    main()
